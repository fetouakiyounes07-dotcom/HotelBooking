using HotelBooking.Application.Availability;
using HotelBooking.Application.Common;

namespace HotelBooking.Application.Abstractions;

/// <summary>
/// Disponibilité des chambres sur un séjour demi-ouvert [checkIn, checkOut).
/// Une chambre est occupée par une réservation dont le statut figure dans ReservationRules.OccupyingStatuses,
/// ou par un RoomBlock, dès que les dates se chevauchent.
/// </summary>
public interface IAvailabilityService
{
    /// <summary>
    /// Vrai si la chambre existe, est active, et n'est ni réservée ni bloquée sur [checkIn, checkOut).
    /// <paramref name="excludeReservationId"/> ignore une réservation (cas de la modification de cette réservation).
    /// Faux si le séjour est invalide.
    /// </summary>
    Task<bool> IsRoomAvailableAsync(
        int roomId,
        DateOnly checkIn,
        DateOnly checkOut,
        int? excludeReservationId = null,
        CancellationToken cancellationToken = default);

    /// <summary>Chambres actives libres sur le séjour demandé, filtrées, triées et paginées côté serveur.</summary>
    Task<PagedResult<AvailableRoomDto>> SearchAvailableRoomsAsync(
        AvailabilitySearchQuery query,
        CancellationToken cancellationToken = default);
}
