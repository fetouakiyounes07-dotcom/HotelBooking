using HotelBooking.Application.Common;
using HotelBooking.Application.Reservations;

namespace HotelBooking.Application.Abstractions;

/// <summary>
/// Liste des réservations pour le back-office (lecture seule), la plus récente arrivée d'abord.
/// Réservée aux comptes Admin actifs : un autre compte reçoit une page vide.
/// </summary>
public interface IReservationBackOffice
{
    Task<PagedResult<ReservationListItemDto>> SearchAsync(
        int staffUserId, int page, int pageSize, CancellationToken cancellationToken = default);
}
