using HotelBooking.Application.Dashboard;

namespace HotelBooking.Application.Abstractions;

/// <summary>Indicateurs du tableau de bord, réservés aux comptes Admin actifs. Null si non autorisé.</summary>
public interface IDashboardQueries
{
    Task<DashboardSummaryDto?> GetSummaryAsync(int staffUserId, CancellationToken cancellationToken = default);
}
