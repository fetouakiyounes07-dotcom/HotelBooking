using System.Globalization;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Alerts;
using HotelBooking.Application.Common;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Alerts;

/// <summary>
/// Alertes calculées à chaque appel, sans rien enregistrer : arrivées du jour, départs du jour, et soldes impayés
/// des séjours qui arrivent dans la fenêtre PaymentRules.DueWindowDays ou sont en cours.
/// Réservé aux Admin actifs. Aucune donnée personnelle dans les messages : la référence et le numéro de chambre suffisent.
/// </summary>
public sealed class OperationalAlerts : IOperationalAlerts
{
    private readonly HotelDbContext _db;
    private readonly TimeProvider _timeProvider;

    public OperationalAlerts(HotelDbContext db, TimeProvider timeProvider)
    {
        _db = db;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<OperationalAlertDto>> GetAlertsAsync(
        int staffUserId, CancellationToken cancellationToken = default)
    {
        if (!await _db.Users.AsNoTracking().AnyAsync(
                u => u.Id == staffUserId && u.IsActive && u.Role == UserRole.Admin, cancellationToken))
        {
            return Array.Empty<OperationalAlertDto>();
        }

        var today = _timeProvider.HotelToday();
        var windowEnd = today.AddDays(PaymentRules.DueWindowDays);

        var candidates = await _db.Reservations.AsNoTracking()
            .Where(r => r.CheckOut >= today && r.CheckIn <= windowEnd && ReservationRules.OccupyingStatuses.Contains(r.Status))
            .OrderBy(r => r.CheckIn)
            .ThenBy(r => r.Id)
            .Select(r => new
            {
                r.Id,
                r.Reference,
                RoomNumber = r.Room.Number,
                r.CheckIn,
                r.CheckOut,
                Total = r.TotalAmount,
                Paid = r.Payments.Sum(p => (decimal?)p.Amount) ?? 0m
            })
            .ToListAsync(cancellationToken);

        var alerts = new List<OperationalAlertDto>();

        foreach (var arrival in candidates.Where(c => c.CheckIn == today))
        {
            alerts.Add(new OperationalAlertDto(
                AlertType.ArrivalToday, AlertSeverity.Info,
                $"Arrivée aujourd'hui, chambre {arrival.RoomNumber}.",
                arrival.Id, arrival.Reference, null));
        }

        foreach (var departure in candidates.Where(c => c.CheckOut == today))
        {
            alerts.Add(new OperationalAlertDto(
                AlertType.DepartureToday, AlertSeverity.Info,
                $"Départ aujourd'hui, chambre {departure.RoomNumber}.",
                departure.Id, departure.Reference, null));
        }

        foreach (var unpaid in candidates.Where(c => PaymentRules.HasBalance(c.Total, c.Paid)))
        {
            alerts.Add(new OperationalAlertDto(
                AlertType.PaymentPending, AlertSeverity.Warning,
                $"Solde à régler pour l'arrivée du {unpaid.CheckIn.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}, chambre {unpaid.RoomNumber}.",
                unpaid.Id, unpaid.Reference, PaymentRules.Balance(unpaid.Total, unpaid.Paid)));
        }

        return alerts;
    }
}
