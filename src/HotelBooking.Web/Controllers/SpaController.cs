using System.Globalization;
using System.Security.Claims;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Spa;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Web.Models.Spa;
using HotelBooking.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.Web.Controllers;

/// <summary>
/// Catalogue public du spa, et demandes de soin du client connecté (rôle Customer).
/// Une demande n'est pas un rendez-vous : elle est enregistrée « en attente » et confirmée par le spa.
/// La décision du spa est notifiée au client par e-mail (ISpaRequestDecisionService). Logs : identifiants uniquement, jamais les précisions saisies.
/// </summary>
public sealed class SpaController : Controller
{
    /// <summary>Clé TempData : une demande vient d'être envoyée, pour afficher le message une seule fois.</summary>
    private const string RequestSentKey = "SpaRequestSent";

    private readonly ISpaCatalog _catalog;
    private readonly ISpaBookingRequestRepository _requests;
    private readonly ICustomerDirectory _customers;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SpaController> _logger;

    public SpaController(
        ISpaCatalog catalog,
        ISpaBookingRequestRepository requests,
        ICustomerDirectory customers,
        TimeProvider timeProvider,
        ILogger<SpaController> logger)
    {
        _catalog = catalog;
        _requests = requests;
        _customers = customers;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
        => View(await _catalog.GetCategoriesAsync(cancellationToken));

    /// <summary>GET /Spa/Category/{id} : prestations actives d'une catégorie, et liens vers les autres.</summary>
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Category(int id, CancellationToken cancellationToken)
    {
        var categories = await _catalog.GetCategoriesAsync(cancellationToken);
        var category = categories.FirstOrDefault(c => c.Id == id);
        if (category is null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return View("NotFound");
        }

        return View(new SpaCategoryViewModel(category, categories.Where(c => c.Id != id).ToList()));
    }

    /// <summary>GET /Spa/Request/{id} : page de la prestation, avec le formulaire de demande de soin.</summary>
    [HttpGet]
    [Authorize(Roles = nameof(UserRole.Customer))]
    [ActionName("Request")]
    public async Task<IActionResult> RequestForm(int id, CancellationToken cancellationToken)
    {
        if (await GetCurrentCustomerIdAsync(cancellationToken) is null)
        {
            return NoCustomerProfile();
        }

        var model = new SpaRequestViewModel
        {
            Service = await _catalog.GetServiceAsync(id, cancellationToken),
            Today = _timeProvider.HotelToday()
        };

        if (model.Service is null)
        {
            return ServiceNotFound();
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = nameof(UserRole.Customer))]
    [ActionName("Request")]
    public async Task<IActionResult> SubmitRequest(
        int id,
        [Bind(nameof(SpaRequestViewModel.RequestedDate), nameof(SpaRequestViewModel.RequestedTime),
            nameof(SpaRequestViewModel.Notes))]
        SpaRequestViewModel model,
        CancellationToken cancellationToken)
    {
        if (await GetCurrentCustomerIdAsync(cancellationToken) is not { } customerId)
        {
            return NoCustomerProfile();
        }

        model.Service = await _catalog.GetServiceAsync(id, cancellationToken);
        model.Today = _timeProvider.HotelToday();

        if (model.Service is null)
        {
            return ServiceNotFound();
        }

        // Contrôles anticipés pour des messages par champ ; le dépôt les refait avant d'enregistrer.
        if (model.RequestedDate is { } date && !SpaBookingRules.IsNotInPast(date, model.Today))
        {
            AddError(SpaBookingRequestError.DateInPast);
        }

        if (model.RequestedTime is { } time && !SpaBookingRules.IsWithinOpeningHours(time))
        {
            AddError(SpaBookingRequestError.OutsideOpeningHours);
        }

        if (!model.Service.IsActive || !ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _requests.CreateAsync(
            new CreateSpaBookingRequest(customerId, id, model.RequestedDate!.Value, model.RequestedTime!.Value, model.Notes),
            model.Today,
            cancellationToken);

        if (!result.Succeeded)
        {
            _logger.LogInformation(
                "Demande de soin refusée pour le client {CustomerId}, prestation {SpaServiceId} : {SpaBookingRequestError}",
                customerId, id, result.Error);

            AddError(result.Error.Value);
            if (result.Error == SpaBookingRequestError.ServiceInactive)
            {
                model.Service = model.Service with { IsActive = false };
            }

            return View(model);
        }

        _logger.LogInformation(
            "Demande de soin {SpaBookingRequestId} envoyée par le client {CustomerId}",
            result.Request.Id, customerId);

        // POST puis redirection (PRG) : un rafraîchissement de la liste ne renvoie pas la demande.
        TempData[RequestSentKey] = true;
        return RedirectToAction(nameof(MyRequests));
    }

    /// <summary>GET /Spa/MyRequests : demandes de soin du client connecté, de la plus récente à la plus ancienne.</summary>
    [HttpGet]
    [Authorize(Roles = nameof(UserRole.Customer))]
    public async Task<IActionResult> MyRequests(int page = 1, CancellationToken cancellationToken = default)
    {
        if (await GetCurrentCustomerIdAsync(cancellationToken) is not { } customerId)
        {
            return NoCustomerProfile();
        }

        var requests = await _requests.GetByCustomerAsync(
            customerId, Math.Max(1, page), SpaRequestListViewModel.PageSize, cancellationToken);

        // Page au-delà de la dernière (lien ancien ou saisi à la main) : on revient sur la dernière page.
        if (requests.Items.Count == 0 && requests.TotalCount > 0)
        {
            return RedirectToAction(nameof(MyRequests), new { page = requests.TotalPages });
        }

        var justSent = TempData[RequestSentKey] is true;
        return View(new SpaRequestListViewModel(requests, justSent));
    }

    private void AddError(SpaBookingRequestError error)
    {
        var (key, message) = error switch
        {
            SpaBookingRequestError.DateInPast =>
                (nameof(SpaRequestViewModel.RequestedDate), "La date souhaitée ne peut pas être passée."),
            SpaBookingRequestError.OutsideOpeningHours =>
                (nameof(SpaRequestViewModel.RequestedTime), string.Create(CultureInfo.InvariantCulture,
                    $"L'heure souhaitée doit être comprise entre {SpaBookingRules.OpeningTime:HH:mm} et {SpaBookingRules.ClosingTime:HH:mm}.")),
            SpaBookingRequestError.NotesTooLong =>
                (nameof(SpaRequestViewModel.Notes), string.Create(CultureInfo.InvariantCulture,
                    $"Les précisions ne doivent pas dépasser {SpaBookingRules.MaxNotesLength} caractères.")),
            SpaBookingRequestError.ServiceNotFound =>
                (string.Empty, "Cette prestation n'existe pas."),
            SpaBookingRequestError.ServiceInactive =>
                (string.Empty, "Cette prestation n'est plus proposée."),
            SpaBookingRequestError.CustomerNotFound =>
                (string.Empty, "Votre fiche client est introuvable. Contactez la réception pour finaliser votre demande."),
            _ => (string.Empty, "La demande n'a pas pu être enregistrée.")
        };

        // Un même message n'est ajouté qu'une fois (contrôle anticipé puis refus du dépôt).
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
        _logger.LogWarning(
            "Compte {UserId} sans fiche client : demande de soin impossible",
            User.FindFirstValue(ClaimTypes.NameIdentifier));
        return View(nameof(NoCustomerProfile));
    }

    private ViewResult ServiceNotFound()
    {
        Response.StatusCode = StatusCodes.Status404NotFound;
        return View("ServiceNotFound");
    }
}
