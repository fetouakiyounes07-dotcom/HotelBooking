using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Common;
using HotelBooking.Application.Dashboard;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Dashboard;

/// <summary>
/// Indicateurs du tableau de bord. Occupation et disponibilité sont calculées jour par jour sur les chambres actives,
/// à partir des séjours occupants et des blocages ; les montants restent en lecture seule.
/// </summary>
public sealed class DashboardQueries : IDashboardQueries
{
    public const int ForecastDays = 7;

    private readonly HotelDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly IOperationalAlerts _alerts;

    public DashboardQueries(HotelDbContext db, TimeProvider timeProvider, IOperationalAlerts alerts)
    {
        _db = db;
        _timeProvider = timeProvider;
        _alerts = alerts;
    }

    public async Task<DashboardSummaryDto?> GetSummaryAsync(int staffUserId, CancellationToken cancellationToken = default)
    {
        if (!await _db.Users.AsNoTracking().AnyAsync(
                u => u.Id == staffUserId && u.IsActive && u.Role == UserRole.Admin, cancellationToken))
        {
            return null;
        }

        var today = _timeProvider.HotelToday();
        var horizon = today.AddDays(ForecastDays);
        var dayStartUtc = ToUtc(today);
        var dayEndUtc = ToUtc(today.AddDays(1));

        var activeRoomIds = (await _db.Rooms.AsNoTracking()
            .Where(r => r.IsActive)
            .Select(r => r.Id)
            .ToListAsync(cancellationToken)).ToHashSet();

        // Séjours qui touchent la fenêtre : le départ du jour est gardé pour compter les départs, sans occuper la nuit.
        var stays = await _db.Reservations.AsNoTracking()
            .Where(r => r.CheckIn < horizon && r.CheckOut >= today && ReservationRules.OccupyingStatuses.Contains(r.Status))
            .Select(r => new { r.RoomId, r.CheckIn, r.CheckOut })
            .ToListAsync(cancellationToken);

        var blocks = await _db.RoomBlocks.AsNoTracking()
            .Where(b => b.StartDate < horizon && b.EndDate > today)
            .Select(b => new { b.RoomId, b.StartDate, b.EndDate })
            .ToListAsync(cancellationToken);

        var days = new List<DayOccupancyDto>(ForecastDays);
        for (var offset = 0; offset < ForecastDays; offset++)
        {
            var day = today.AddDays(offset);
            var occupied = stays
                .Where(s => s.CheckIn <= day && day < s.CheckOut && activeRoomIds.Contains(s.RoomId))
                .Select(s => s.RoomId)
                .ToHashSet();
            var blocked = blocks
                .Where(b => b.StartDate <= day && day < b.EndDate
                            && activeRoomIds.Contains(b.RoomId) && !occupied.Contains(b.RoomId))
                .Select(b => b.RoomId)
                .ToHashSet();
            var free = Math.Max(0, activeRoomIds.Count - occupied.Count - blocked.Count);
            days.Add(new DayOccupancyDto(day, occupied.Count, blocked.Count, free));
        }

        var tonight = days[0];
        var arrivals = stays.Count(s => s.CheckIn == today);
        var departures = stays.Count(s => s.CheckOut == today);

        var newReservations = await _db.Reservations.AsNoTracking()
            .CountAsync(r => r.CreatedAtUtc >= dayStartUtc && r.CreatedAtUtc < dayEndUtc, cancellationToken);

        var openStays = await _db.Reservations.AsNoTracking()
            .Where(r => r.CheckOut > today && ReservationRules.OccupyingStatuses.Contains(r.Status))
            .Select(r => new { r.TotalAmount, Paid = r.Payments.Sum(p => (decimal?)p.Amount) ?? 0m })
            .ToListAsync(cancellationToken);
        var openBalance = openStays
            .Where(s => PaymentRules.HasBalance(s.TotalAmount, s.Paid))
            .Sum(s => PaymentRules.Balance(s.TotalAmount, s.Paid));

        var collected = await _db.Payments.AsNoTracking()
            .Where(p => p.PaidAt >= dayStartUtc && p.PaidAt < dayEndUtc)
            .SumAsync(p => (decimal?)p.Amount, cancellationToken) ?? 0m;

        var alerts = await _alerts.GetAlertsAsync(staffUserId, cancellationToken);
        var pendingPayments = alerts.Count(a => a.Type == AlertType.PaymentPending);

        return new DashboardSummaryDto(
            today,
            activeRoomIds.Count,
            tonight.Occupied,
            tonight.Blocked,
            arrivals,
            departures,
            newReservations,
            openBalance,
            collected,
            pendingPayments,
            alerts.Count,
            days);
    }

    /// <summary>Début du jour de l'hôtel, exprimé en UTC (les colonnes de date-heure sont en UTC).</summary>
    private DateTime ToUtc(DateOnly day)
        => TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue), _timeProvider.LocalTimeZone);
}
