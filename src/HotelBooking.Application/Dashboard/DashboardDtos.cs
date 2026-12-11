namespace HotelBooking.Application.Dashboard;

/// <summary>Occupation d'un jour : chambres actives occupées, bloquées (travaux...) et libres.</summary>
public sealed record DayOccupancyDto(DateOnly Date, int Occupied, int Blocked, int Free);

/// <summary>
/// Indicateurs du tableau de bord pour la date de l'hôtel. Occupation et disponibilité ne comptent que les chambres actives.
/// Les encaissements et créations du jour suivent le fuseau de l'hôtel, converti en UTC pour les colonnes UTC.
/// </summary>
public sealed record DashboardSummaryDto(
    DateOnly Today,
    int ActiveRooms,
    int OccupiedTonight,
    int BlockedTonight,
    int ArrivalsToday,
    int DeparturesToday,
    int NewReservationsToday,
    decimal OpenBalance,
    decimal CollectedToday,
    int PendingPaymentCount,
    int AlertCount,
    IReadOnlyList<DayOccupancyDto> NextDays)
{
    public int FreeTonight => Math.Max(0, ActiveRooms - OccupiedTonight - BlockedTonight);

    /// <summary>Part des chambres actives occupées ce soir, entre 0 et 1.</summary>
    public decimal OccupancyRate => ActiveRooms == 0 ? 0m : Math.Round((decimal)OccupiedTonight / ActiveRooms, 4);
}
