using System.Data;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Common;
using HotelBooking.Application.Payments;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Persistence;
using HotelBooking.Infrastructure.Reservations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Infrastructure.Payments;

/// <summary>
/// Paiements des réservations, réservés aux Admin actifs. L'enregistrement prend le verrou de réservation dans une
/// transaction Serializable : le solde lu est le solde écrit, deux paiements simultanés ne peuvent pas le dépasser.
/// Journaux : identifiants et codes d'erreur uniquement (jamais les montants ni les noms).
/// </summary>
public sealed class PaymentManagement : IPaymentManagement
{
    public const int MaxOpenReservations = 200;

    private readonly HotelDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PaymentManagement> _logger;

    public PaymentManagement(HotelDbContext db, TimeProvider timeProvider, ILogger<PaymentManagement> logger)
    {
        _db = db;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<IReadOnlyList<OpenReservationDto>> GetOpenReservationsAsync(
        int staffUserId, CancellationToken cancellationToken = default)
    {
        if (!await IsAdministratorAsync(staffUserId, cancellationToken))
        {
            return Array.Empty<OpenReservationDto>();
        }

        var today = _timeProvider.HotelToday();
        return await _db.Reservations.AsNoTracking()
            .Where(r => r.CheckOut > today && ReservationRules.OccupyingStatuses.Contains(r.Status))
            .OrderBy(r => r.CheckIn)
            .ThenBy(r => r.Id)
            .Take(MaxOpenReservations)
            .Select(r => new OpenReservationDto(
                r.Id,
                r.Reference,
                r.Customer.FirstName + " " + r.Customer.LastName,
                r.Room.Number,
                r.CheckIn,
                r.CheckOut,
                r.TotalAmount,
                r.Payments.Sum(p => (decimal?)p.Amount) ?? 0m))
            .ToListAsync(cancellationToken);
    }

    public async Task<ReservationPaymentsDto?> GetReservationPaymentsAsync(
        int staffUserId, int reservationId, CancellationToken cancellationToken = default)
    {
        if (!await IsAdministratorAsync(staffUserId, cancellationToken))
        {
            return null;
        }

        var reservation = await _db.Reservations.AsNoTracking()
            .Where(r => r.Id == reservationId)
            .Select(r => new { r.Id, r.Reference, r.TotalAmount })
            .FirstOrDefaultAsync(cancellationToken);
        if (reservation is null)
        {
            return null;
        }

        var payments = await _db.Payments.AsNoTracking()
            .Where(p => p.ReservationId == reservationId)
            .OrderBy(p => p.PaidAt)
            .ThenBy(p => p.Id)
            .Select(p => new PaymentDto(p.Id, p.Amount, p.Method, p.PaidAt, p.Reference))
            .ToListAsync(cancellationToken);

        return new ReservationPaymentsDto(reservation.Id, reservation.Reference, reservation.TotalAmount, payments);
    }

    public async Task<PaymentResult> RecordPaymentAsync(
        int staffUserId, int reservationId, RecordPaymentRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await IsAdministratorAsync(staffUserId, cancellationToken))
        {
            return PaymentResult.Failure(PaymentError.NotAuthorized);
        }

        if (!PaymentRules.IsValidAmount(request.Amount))
        {
            return PaymentResult.Failure(PaymentError.InvalidAmount);
        }

        if (!PaymentRules.IsValidReference(request.Reference))
        {
            return PaymentResult.Failure(PaymentError.InvalidReference);
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await BookingLock.AcquireAsync(_db, cancellationToken);

        var reservation = await _db.Reservations.FirstOrDefaultAsync(r => r.Id == reservationId, cancellationToken);
        if (reservation is null)
        {
            return Refuse(reservationId, PaymentError.NotFound);
        }

        if (reservation.Status == ReservationStatus.Cancelled)
        {
            return Refuse(reservationId, PaymentError.ReservationCancelled);
        }

        var paid = await _db.Payments
            .Where(p => p.ReservationId == reservationId)
            .SumAsync(p => (decimal?)p.Amount, cancellationToken) ?? 0m;
        var balance = PaymentRules.Balance(reservation.TotalAmount, paid);
        if (!PaymentRules.IsWithinBalance(request.Amount, balance))
        {
            return Refuse(reservationId, PaymentError.AmountExceedsBalance);
        }

        var payment = new Payment
        {
            ReservationId = reservationId,
            Amount = request.Amount,
            Method = request.Method,
            PaidAt = _timeProvider.GetUtcNow().UtcDateTime,
            Reference = TextRules.NormalizeOptional(request.Reference)
        };
        _db.Payments.Add(payment);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Paiement {PaymentId} enregistré sur la réservation {ReservationId} par le compte {UserId}",
            payment.Id, reservationId, staffUserId);
        return PaymentResult.Success(new PaymentDto(payment.Id, payment.Amount, payment.Method, payment.PaidAt, payment.Reference));
    }

    private PaymentResult Refuse(int reservationId, PaymentError error)
    {
        _logger.LogInformation(
            "Paiement non enregistré sur la réservation {ReservationId} : {PaymentError}", reservationId, error);
        return PaymentResult.Failure(error);
    }

    private async Task<bool> IsAdministratorAsync(int staffUserId, CancellationToken cancellationToken)
        => await _db.Users.AsNoTracking().AnyAsync(
            u => u.Id == staffUserId && u.IsActive && u.Role == UserRole.Admin, cancellationToken);
}
