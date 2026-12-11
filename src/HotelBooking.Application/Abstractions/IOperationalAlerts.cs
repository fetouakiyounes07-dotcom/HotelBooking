using HotelBooking.Application.Alerts;

namespace HotelBooking.Application.Abstractions;

/// <summary>
/// Alertes du jour et des séjours proches : arrivées et départs d'aujourd'hui, soldes à régler.
/// Calculées à chaque appel, réservées aux comptes Admin actifs. Vide si non autorisé.
/// </summary>
public interface IOperationalAlerts
{
    Task<IReadOnlyList<OperationalAlertDto>> GetAlertsAsync(int staffUserId, CancellationToken cancellationToken = default);
}
