using HotelBooking.Application.Vouchers;

namespace HotelBooking.Application.Abstractions;

/// <summary>
/// Bon de réservation PDF avec QR Code. Renvoie null, sans distinction, si la réservation n'existe pas,
/// n'appartient pas au client demandé, ou si le compte demandé n'est pas un Admin actif.
/// </summary>
public interface IReservationVoucherService
{
    Task<ReservationVoucherFile?> CreateForCustomerAsync(
        int customerId, int reservationId, CancellationToken cancellationToken = default);

    Task<ReservationVoucherFile?> CreateForStaffAsync(
        int staffUserId, int reservationId, CancellationToken cancellationToken = default);
}
