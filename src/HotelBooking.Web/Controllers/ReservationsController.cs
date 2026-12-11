using System.Globalization;
using System.Security.Claims;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Email;
using HotelBooking.Application.Reservations;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Web.Models.Reservations;
using HotelBooking.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.Web.Controllers;

/// <summary>
/// Réservation en ligne et historique du client connecté. La création passe par
/// IReservationRepository.CreateAsync (transaction Serializable, tarif figé, référence générée) ;
/// un client ne voit jamais que ses propres réservations.
/// Logs : identifiants et références uniquement, aucune donnée personnelle.
/// </summary>
[Authorize(Roles = nameof(UserRole.Customer))]
public sealed class ReservationsController : Controller
{
    /// <summary>Clé TempData : référence tout juste créée, pour afficher le bandeau de confirmation une seule fois.</summary>
    private const string CreatedReferenceKey = "CreatedReservationReference";

    private readonly IReservationRepository _reservations;
    private readonly IRoomCatalog _catalog;
    private readonly IAvailabilityService _availability;
    private readonly ICustomerDirectory _customers;
    private readonly IReservationVoucherService _vouchers;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ReservationsController> _logger;

    public ReservationsController(
        IReservationRepository reservations,
        IRoomCatalog catalog,
        IAvailabilityService availability,
        ICustomerDirectory customers,
        IReservationVoucherService vouchers,
        TimeProvider timeProvider,
        ILogger<ReservationsController> logger)
    {
        _reservations = reservations;
        _catalog = catalog;
        _availability = availability;
        _customers = customers;
        _vouchers = vouchers;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int page = 1, CancellationToken cancellationToken = default)
    {
        if (await GetCurrentCustomerIdAsync(cancellationToken) is not { } customerId)
        {
            return NoCustomerProfile();
        }

        var reservations = await _reservations.GetByCustomerAsync(
            customerId, Math.Max(1, page), ReservationListViewModel.PageSize, cancellationToken);

        // Page au-delà de la dernière (lien ancien ou saisi à la main) : on revient sur la dernière page.
        if (reservations.Items.Count == 0 && reservations.TotalCount > 0)
        {
            return RedirectToAction(nameof(Index), new { page = reservations.TotalPages });
        }

        return View(new ReservationListViewModel(reservations));
    }

    /// <summary>Récapitulatif de la chambre et saisie des occupants, depuis un lien de la recherche.</summary>
    [HttpGet]
    public async Task<IActionResult> Create(
        int? roomId,
        DateOnly? checkIn,
        DateOnly? checkOut,
        CancellationToken cancellationToken)
    {
        if (await GetCurrentCustomerIdAsync(cancellationToken) is null)
        {
            return NoCustomerProfile();
        }

        // Lien incomplet ou illisible : la chambre et les dates se choisissent sur la recherche.
        if (roomId is null || checkIn is null || checkOut is null)
        {
            return RedirectToAction(nameof(RoomsController.Search), "Rooms");
        }

        var model = new ReservationCreateViewModel { RoomId = roomId, CheckIn = checkIn, CheckOut = checkOut };
        model.Room = await _catalog.GetRoomSummaryAsync(model.RoomId.Value, cancellationToken);
        model.CanSubmit = CheckBookable(model);

        // Vérification anticipée, pour prévenir tout de suite ; la vérification qui fait foi a lieu à la création.
        if (model.CanSubmit && !await _availability.IsRoomAvailableAsync(
                model.RoomId.Value, model.CheckIn!.Value, model.CheckOut!.Value, null, cancellationToken))
        {
            AddReservationError(ReservationError.RoomUnavailable, model.Room!);
            model.CanSubmit = false;
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind(nameof(ReservationCreateViewModel.RoomId), nameof(ReservationCreateViewModel.CheckIn),
            nameof(ReservationCreateViewModel.CheckOut), nameof(ReservationCreateViewModel.Adults),
            nameof(ReservationCreateViewModel.Children))]
        ReservationCreateViewModel model,
        CancellationToken cancellationToken)
    {
        if (await GetCurrentCustomerIdAsync(cancellationToken) is not { } customerId)
        {
            return NoCustomerProfile();
        }

        if (model.RoomId is null)
        {
            return RedirectToAction(nameof(RoomsController.Search), "Rooms");
        }

        model.Room = await _catalog.GetRoomSummaryAsync(model.RoomId.Value, cancellationToken);
        model.CanSubmit = CheckBookable(model);

        if (!model.CanSubmit || !ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _reservations.CreateAsync(
            new CreateReservationRequest(
                customerId,
                model.RoomId.Value,
                model.CheckIn!.Value,
                model.CheckOut!.Value,
                model.Adults,
                model.Children),
            cancellationToken);

        if (!result.Succeeded)
        {
            _logger.LogInformation(
                "Réservation refusée pour le client {CustomerId}, chambre {RoomId} : {ReservationError}",
                customerId, model.RoomId, result.Error);

            AddReservationError(result.Error.Value, model.Room!);
            // Seul un problème d'occupants se corrige dans ce formulaire ; sinon, il faut revenir à la recherche.
            model.CanSubmit = result.Error == ReservationError.CapacityExceeded;
            return View(model);
        }

        _logger.LogInformation(
            "Réservation {Reference} créée en ligne par le client {CustomerId}",
            result.Reservation.Reference, customerId);

        // POST puis redirection (PRG) : un rafraîchissement de la page de confirmation ne recrée rien.
        TempData[CreatedReferenceKey] = result.Reservation.Reference;
        return RedirectToAction(nameof(Confirmation), new { reference = result.Reservation.Reference });
    }

    /// <summary>Détail d'une réservation du client connecté ; sert aussi de page de confirmation après la création.</summary>
    [HttpGet]
    public async Task<IActionResult> Confirmation(string? reference, CancellationToken cancellationToken)
    {
        if (await GetCurrentCustomerIdAsync(cancellationToken) is not { } customerId)
        {
            return NoCustomerProfile();
        }

        if (string.IsNullOrWhiteSpace(reference) || reference.Trim().Length != ReservationReference.Length)
        {
            return ReservationNotFound();
        }

        var reservation = await _reservations.GetByReferenceAsync(reference, cancellationToken);

        // La réservation d'un autre client est traitée comme inexistante : on ne révèle pas qu'elle existe.
        if (reservation is null || reservation.CustomerId != customerId)
        {
            return ReservationNotFound();
        }

        ViewData["JustCreated"] = TempData[CreatedReferenceKey] is string created
            && string.Equals(created, reservation.Reference, StringComparison.Ordinal);

        return View(reservation);
    }

    /// <summary>Bon de réservation PDF (QR Code) d'une réservation du client connecté.</summary>
    [HttpGet]
    public async Task<IActionResult> Voucher(string? reference, CancellationToken cancellationToken)
    {
        if (await GetCurrentCustomerIdAsync(cancellationToken) is not { } customerId)
        {
            return NoCustomerProfile();
        }

        if (string.IsNullOrWhiteSpace(reference) || reference.Trim().Length != ReservationReference.Length)
        {
            return ReservationNotFound();
        }

        var reservation = await _reservations.GetByReferenceAsync(reference, cancellationToken);
        if (reservation is null || reservation.CustomerId != customerId)
        {
            return ReservationNotFound();
        }

        var file = await _vouchers.CreateForCustomerAsync(customerId, reservation.Id, cancellationToken);
        if (file is null)
        {
            return ReservationNotFound();
        }

        return File(file.Content, "application/pdf", file.FileName);
    }

    /// <summary>
    /// Contrôles qui empêchent toute réservation en l'état (dates, chambre), ajoutés à ModelState.
    /// La capacité et la disponibilité sont vérifiées par le dépôt, dans la transaction.
    /// </summary>
    private bool CheckBookable(ReservationCreateViewModel model)
    {
        var bookable = true;

        if (model.CheckIn is { } checkIn && model.CheckOut is { } checkOut)
        {
            if (!ReservationRules.IsValidStay(checkIn, checkOut))
            {
                ModelState.AddModelError(nameof(model.CheckOut), "La date de départ doit être postérieure à la date d'arrivée.");
                bookable = false;
            }

            if (!ReservationRules.IsNotInPast(checkIn, _timeProvider.HotelToday()))
            {
                ModelState.AddModelError(nameof(model.CheckIn), "La date d'arrivée ne peut pas être passée.");
                bookable = false;
            }
        }
        else
        {
            // Les messages « obligatoire » sont déjà dans ModelState (annotations [Required]).
            bookable = false;
        }

        if (model.Room is null)
        {
            ModelState.AddModelError(string.Empty, "Cette chambre n'existe pas.");
            bookable = false;
        }
        else if (!model.Room.IsActive)
        {
            ModelState.AddModelError(string.Empty, "Cette chambre n'est plus proposée à la réservation.");
            bookable = false;
        }

        return bookable;
    }

    private void AddReservationError(ReservationError error, RoomSummaryDto room)
    {
        var (key, message) = error switch
        {
            ReservationError.InvalidStay =>
                (nameof(ReservationCreateViewModel.CheckOut), "La date de départ doit être postérieure à la date d'arrivée."),
            ReservationError.RoomNotFound =>
                (string.Empty, "Cette chambre n'existe pas."),
            ReservationError.RoomInactive =>
                (string.Empty, "Cette chambre n'est plus proposée à la réservation."),
            ReservationError.CustomerNotFound =>
                (string.Empty, "Votre fiche client est introuvable. Contactez la réception pour finaliser votre réservation."),
            ReservationError.CapacityExceeded =>
                (string.Empty, string.Create(CultureInfo.InvariantCulture,
                    $"Il faut au moins un adulte, et pas plus de {room.Capacity} personne(s) au total dans cette chambre.")),
            ReservationError.RoomUnavailable =>
                (string.Empty, "Cette chambre n'est plus disponible pour ces dates. Choisissez d'autres dates ou une autre chambre."),
            _ => (string.Empty, "La réservation n'a pas pu être enregistrée.")
        };

        ModelState.AddModelError(key, message);
    }

    /// <summary>Fiche client du compte connecté, ou null si le compte n'en a pas.</summary>
    private async Task<int?> GetCurrentCustomerIdAsync(CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None,
                CultureInfo.InvariantCulture, out var userId))
        {
            return null;
        }

        return await _customers.GetCustomerIdByUserIdAsync(userId, cancellationToken);
    }

    private ViewResult NoCustomerProfile()
    {
        _logger.LogWarning(
            "Compte {UserId} sans fiche client : réservation en ligne impossible",
            User.FindFirstValue(ClaimTypes.NameIdentifier));
        return View(nameof(NoCustomerProfile));
    }

    private ViewResult ReservationNotFound()
    {
        Response.StatusCode = StatusCodes.Status404NotFound;
        return View("NotFound");
    }
}
