using System.Globalization;
using System.Security.Claims;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Common;
using HotelBooking.Application.Email;
using HotelBooking.Application.Restaurant;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Web.Models.Restaurant;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.Web.Controllers;

/// <summary>
/// Réservation de tables du restaurant par le client connecté (rôle Customer). Un visiteur non connecté est
/// redirigé vers la page de connexion par le schéma de cookies, puis ramené ici (ReturnUrl).
/// La table est attribuée par IRestaurantBookingService (transaction Serializable) ; un client ne voit et
/// n'annule que ses propres réservations. Le téléphone affiché vient de la fiche client (Customer.Phone).
/// Logs : CustomerId, BookingId, référence et motif uniquement ; jamais l'adresse, le téléphone ni les précisions.
/// </summary>
[Authorize(Roles = nameof(UserRole.Customer))]
[AutoValidateAntiforgeryToken]
public sealed class RestaurantController : Controller
{
    /// <summary>Clé TempData : référence tout juste créée, pour afficher le bandeau de confirmation une seule fois.</summary>
    private const string BookedReferenceKey = "RestaurantBookedReference";

    /// <summary>Clés TempData : bandeaux de la liste après une annulation (réussie ou refusée).</summary>
    private const string SuccessKey = "RestaurantSuccess";
    private const string ErrorKey = "RestaurantError";

    private readonly IRestaurantBookingService _bookings;
    private readonly IRestaurantAvailabilityService _availability;
    private readonly ICustomerDirectory _customers;
    private readonly IEmailQueue _emailQueue;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<RestaurantController> _logger;

    public RestaurantController(
        IRestaurantBookingService bookings,
        IRestaurantAvailabilityService availability,
        ICustomerDirectory customers,
        IEmailQueue emailQueue,
        TimeProvider timeProvider,
        ILogger<RestaurantController> logger)
    {
        _bookings = bookings;
        _availability = availability;
        _customers = customers;
        _emailQueue = emailQueue;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>GET /Restaurant : formulaire de réservation d'une table.</summary>
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        if (await GetCurrentCustomerIdAsync(cancellationToken) is not { } customerId)
        {
            return NoCustomerProfile();
        }

        var model = new RestaurantBookingViewModel();
        await FillDisplayDataAsync(model, customerId, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ActionName(nameof(Index))]
    public async Task<IActionResult> Book(
        [Bind(nameof(RestaurantBookingViewModel.Date), nameof(RestaurantBookingViewModel.StartTime),
            nameof(RestaurantBookingViewModel.PartySize), nameof(RestaurantBookingViewModel.Notes))]
        RestaurantBookingViewModel model,
        CancellationToken cancellationToken)
    {
        if (await GetCurrentCustomerIdAsync(cancellationToken) is not { } customerId)
        {
            return NoCustomerProfile();
        }

        await FillDisplayDataAsync(model, customerId, cancellationToken);

        // Contrôles anticipés pour des messages par champ ; le service les refait avant d'enregistrer.
        // Limite du groupe : la plus grande table active. Au-delà, le service refuserait (NoTableLargeEnough).
        if (model.PartySize is { } partySize)
        {
            if (model.MaxPartySize is { } max)
            {
                if (partySize < 1 || partySize > max)
                {
                    AddError(nameof(RestaurantBookingViewModel.PartySize), RestaurantMessages.PartySizeOutOfRange(max));
                }
            }
            else if (partySize < 1)
            {
                AddBookingError(RestaurantBookingError.InvalidPartySize);
            }
        }

        if (model.StartTime is { } start)
        {
            if (!RestaurantRules.IsValidSlot(start))
            {
                AddBookingError(RestaurantBookingError.InvalidSlot);
            }
            else if (model.Date is { } date)
            {
                var (today, now) = _timeProvider.HotelNow();
                if (!RestaurantRules.IsNotInPast(date, start, today, now))
                {
                    AddBookingError(RestaurantBookingError.SlotInPast);
                }
            }
        }

        if (!ModelState.IsValid)
        {
            return View(nameof(Index), model);
        }

        CreateRestaurantBookingResult result;
        try
        {
            result = await _bookings.BookAsync(
                new CreateRestaurantBookingRequest(
                    customerId, model.Date!.Value, model.StartTime!.Value, model.PartySize!.Value, model.Notes),
                cancellationToken);
        }
        catch (RestaurantBookingLockTimeoutException)
        {
            _logger.LogWarning(
                "Réservation de table du client {CustomerId} interrompue : {Reason}", customerId, "LockTimeout");
            ModelState.AddModelError(string.Empty, RestaurantMessages.Busy);
            return View(nameof(Index), model);
        }

        if (!result.Succeeded)
        {
            _logger.LogInformation(
                "Réservation de table refusée pour le client {CustomerId} : {Reason}", customerId, result.Error);
            AddBookingError(result.Error.Value);
            return View(nameof(Index), model);
        }

        var booking = result.Booking;
        _logger.LogInformation(
            "Réservation de table {BookingId} ({Reference}) créée en ligne par le client {CustomerId}",
            booking.Id, booking.Reference, customerId);

        // E-mail de confirmation : on dépose seulement l'identifiant dans la file, sans attendre le SMTP.
        EnqueueEmail(EmailJob.RestaurantBookingConfirmed(booking.Id), booking.Id, customerId);

        // POST puis redirection (PRG) : un rafraîchissement de la confirmation ne réserve pas une seconde table.
        TempData[BookedReferenceKey] = booking.Reference;
        return RedirectToAction(nameof(Confirmation), new { reference = booking.Reference });
    }

    /// <summary>GET /Restaurant/Confirmation?reference=RB-… : détail d'une réservation du client connecté.</summary>
    [HttpGet]
    public async Task<IActionResult> Confirmation(string? reference, CancellationToken cancellationToken)
    {
        if (await GetCurrentCustomerIdAsync(cancellationToken) is not { } customerId)
        {
            return NoCustomerProfile();
        }

        var booking = string.IsNullOrWhiteSpace(reference)
            ? null
            : await _bookings.GetByReferenceAsync(reference, cancellationToken);

        // La réservation d'un autre client est traitée comme inexistante : on ne révèle pas qu'elle existe.
        if (booking is null || booking.CustomerId != customerId)
        {
            return BookingNotFound();
        }

        var justBooked = TempData[BookedReferenceKey] is string booked
            && string.Equals(booked, booking.Reference, StringComparison.Ordinal);
        var (today, now) = _timeProvider.HotelNow();
        var canCancel = RestaurantRules.CanCancelAt(booking.Status, booking.Date, booking.StartTime, today, now);

        return View(new RestaurantConfirmationViewModel(booking, justBooked, canCancel));
    }

    /// <summary>GET /Restaurant/MyBookings : réservations de table du client, de la plus récente à la plus ancienne.</summary>
    [HttpGet]
    public async Task<IActionResult> MyBookings(int page = 1, CancellationToken cancellationToken = default)
    {
        if (await GetCurrentCustomerIdAsync(cancellationToken) is not { } customerId)
        {
            return NoCustomerProfile();
        }

        var bookings = await _bookings.GetByCustomerAsync(
            customerId, Math.Max(1, page), RestaurantBookingListViewModel.PageSize, cancellationToken);

        // Page au-delà de la dernière (lien ancien ou saisi à la main) : on revient sur la dernière page.
        if (bookings.Items.Count == 0 && bookings.TotalCount > 0)
        {
            return RedirectToAction(nameof(MyBookings), new { page = bookings.TotalPages });
        }

        var (today, now) = _timeProvider.HotelNow();
        return View(new RestaurantBookingListViewModel(
            bookings, today, now, TempData[SuccessKey] as string, TempData[ErrorKey] as string));
    }

    /// <summary>POST /Restaurant/Cancel/{id} : annule une réservation du client, puis revient à la liste.</summary>
    [HttpPost]
    public async Task<IActionResult> Cancel(int id, CancellationToken cancellationToken)
    {
        if (await GetCurrentCustomerIdAsync(cancellationToken) is not { } customerId)
        {
            return NoCustomerProfile();
        }

        CancelRestaurantBookingResult result;
        try
        {
            result = await _bookings.CancelAsync(id, customerId, cancellationToken);
        }
        catch (RestaurantBookingLockTimeoutException)
        {
            _logger.LogWarning(
                "Annulation de la réservation de table {BookingId} du client {CustomerId} interrompue : {Reason}",
                id, customerId, "LockTimeout");
            TempData[ErrorKey] = RestaurantMessages.Busy;
            return RedirectToAction(nameof(MyBookings));
        }

        if (!result.Succeeded)
        {
            _logger.LogInformation(
                "Annulation de la réservation de table {BookingId} refusée pour le client {CustomerId} : {Reason}",
                id, customerId, result.Error);
            TempData[ErrorKey] = RestaurantMessages.ForCancellation(result.Error.Value);
            return RedirectToAction(nameof(MyBookings));
        }

        _logger.LogInformation(
            "Réservation de table {BookingId} annulée en ligne par le client {CustomerId}", id, customerId);

        EnqueueEmail(EmailJob.RestaurantBookingCancelled(id), id, customerId);

        TempData[SuccessKey] = RestaurantMessages.Cancelled;
        return RedirectToAction(nameof(MyBookings));
    }

    private async Task FillDisplayDataAsync(
        RestaurantBookingViewModel model, int customerId, CancellationToken cancellationToken)
    {
        model.Today = _timeProvider.HotelToday();
        model.MaxPartySize = await _availability.GetLargestActiveTableCapacityAsync(cancellationToken);
        model.ContactPhone = await _customers.GetPhoneAsync(customerId, cancellationToken);
    }

    private void EnqueueEmail(EmailJob job, int bookingId, int customerId)
    {
        if (!_emailQueue.TryEnqueue(job))
        {
            _logger.LogWarning(
                "File des e-mails pleine : pas d'e-mail ({Reason}) pour la réservation de table {BookingId} du client {CustomerId}",
                job.Kind, bookingId, customerId);
        }
    }

    private void AddBookingError(RestaurantBookingError error)
    {
        var (key, message) = RestaurantMessages.ForBooking(error);
        AddError(key, message);
    }

    private void AddError(string key, string message)
    {
        // Un même message n'est ajouté qu'une fois (contrôle anticipé puis refus du service).
        if (ModelState.TryGetValue(key, out var entry) && entry.Errors.Any(e => e.ErrorMessage == message))
        {
            return;
        }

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
        _logger.LogWarning("Réservation de table impossible : {Reason}", "NoCustomerProfile");
        return View(nameof(NoCustomerProfile));
    }

    private ViewResult BookingNotFound()
    {
        Response.StatusCode = StatusCodes.Status404NotFound;
        return View("NotFound");
    }
}
