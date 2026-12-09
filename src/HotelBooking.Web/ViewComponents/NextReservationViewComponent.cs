using System.Globalization;
using System.Security.Claims;
using HotelBooking.Application.Abstractions;
using HotelBooking.Domain.Enums;
using HotelBooking.Web.Models.Reservations;
using HotelBooking.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.Web.ViewComponents;

/// <summary>
/// Bloc « Mes réservations » de l'accueil : prochaine réservation d'un client connecté,
/// ou invitation à créer un compte pour un visiteur. Rien pour un compte sans fiche client.
/// Une seule requête, filtrée et triée en base (IReservationRepository.GetNextForCustomerAsync).
/// </summary>
public sealed class NextReservationViewComponent : ViewComponent
{
    private readonly IReservationRepository _reservations;
    private readonly ICustomerDirectory _customers;
    private readonly TimeProvider _timeProvider;

    public NextReservationViewComponent(
        IReservationRepository reservations,
        ICustomerDirectory customers,
        TimeProvider timeProvider)
    {
        _reservations = reservations;
        _customers = customers;
        _timeProvider = timeProvider;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        if (UserClaimsPrincipal.Identity?.IsAuthenticated != true)
        {
            return View(new NextReservationViewModel(NextReservationViewer.Visitor, null));
        }

        if (!UserClaimsPrincipal.IsInRole(nameof(UserRole.Customer))
            || !int.TryParse(UserClaimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None,
                CultureInfo.InvariantCulture, out var userId))
        {
            return Content(string.Empty);
        }

        var cancellationToken = HttpContext.RequestAborted;
        if (await _customers.GetCustomerIdByUserIdAsync(userId, cancellationToken) is not { } customerId)
        {
            return Content(string.Empty);
        }

        var next = await _reservations.GetNextForCustomerAsync(customerId, _timeProvider.HotelToday(), cancellationToken);
        return View(new NextReservationViewModel(NextReservationViewer.Customer, next));
    }
}
