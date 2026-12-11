using HotelBooking.Application.Exports;

namespace HotelBooking.Application.Abstractions;

/// <summary>
/// Export de toutes les réservations (CSV ou Excel), la plus récente arrivée d'abord.
/// Réservé aux comptes Admin actifs : renvoie null pour tout autre compte.
/// </summary>
public interface IReservationExportService
{
    Task<ReservationExportFile?> ExportAsync(
        int staffUserId, ReservationExportFormat format, CancellationToken cancellationToken = default);
}
