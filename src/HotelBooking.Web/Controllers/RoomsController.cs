using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Availability;
using HotelBooking.Domain.Rules;
using HotelBooking.Web.Models.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.Web.Controllers;

/// <summary>
/// Recherche publique de chambres libres. Filtrage, tri et pagination sont faits en base
/// par IAvailabilityService ; les règles de séjour viennent de ReservationRules.
/// </summary>
public sealed class RoomsController : Controller
{
    private readonly IAvailabilityService _availability;
    private readonly IRoomCatalog _catalog;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<RoomsController> _logger;

    public RoomsController(
        IAvailabilityService availability,
        IRoomCatalog catalog,
        TimeProvider timeProvider,
        ILogger<RoomsController> logger)
    {
        _availability = availability;
        _catalog = catalog;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Search(RoomSearchViewModel model, CancellationToken cancellationToken)
    {
        model.RoomTypes = await _catalog.GetRoomTypesAsync(cancellationToken);

        // Premier affichage : formulaire vide, sans message d'erreur.
        if (model.CheckIn is null && model.CheckOut is null)
        {
            ModelState.Clear();
            return View(model);
        }

        if (model.RoomTypeId is { } roomTypeId && model.RoomTypes.All(t => t.Id != roomTypeId))
        {
            ModelState.AddModelError(nameof(model.RoomTypeId), "Type de chambre inconnu.");
        }

        if (model.CheckIn is { } requestedCheckIn && model.CheckOut is { } requestedCheckOut)
        {
            if (!ReservationRules.IsValidStay(requestedCheckIn, requestedCheckOut))
            {
                ModelState.AddModelError(nameof(model.CheckOut), "La date de départ doit être postérieure à la date d'arrivée.");
            }

            if (!ReservationRules.IsNotInPast(requestedCheckIn, Today()))
            {
                ModelState.AddModelError(nameof(model.CheckIn), "La date d'arrivée ne peut pas être passée.");
            }
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var checkIn = model.CheckIn!.Value;
        var checkOut = model.CheckOut!.Value;

        var results = await _availability.SearchAvailableRoomsAsync(
            new AvailabilitySearchQuery(
                checkIn,
                checkOut,
                model.Guests,
                model.RoomTypeId,
                model.Page,
                RoomSearchViewModel.PageSize),
            cancellationToken);

        // Page au-delà de la dernière (lien ancien ou saisi à la main) : on revient sur la dernière page.
        if (results.Items.Count == 0 && results.TotalCount > 0)
        {
            var routeValues = model.ToRouteValues();
            routeValues[nameof(model.Page)] = results.TotalPages.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return RedirectToAction(nameof(Search), routeValues);
        }

        _logger.LogDebug(
            "Recherche de disponibilité du {CheckIn} au {CheckOut}, type {RoomTypeId}, {Guests} personne(s) : {TotalCount} chambre(s)",
            checkIn, checkOut, model.RoomTypeId, model.Guests, results.TotalCount);

        model.Results = results;
        model.Nights = ReservationRules.CountNights(checkIn, checkOut);
        return View(model);
    }

    /// <summary>Date du jour à l'hôtel : date locale du serveur.</summary>
    private DateOnly Today() => DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);
}
