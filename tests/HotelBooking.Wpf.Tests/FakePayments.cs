using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Alerts;
using HotelBooking.Application.Payments;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Wpf.Tests;

/// <summary>
/// Réservations, paiements et alertes en mémoire, avec les mêmes règles de montant et de solde que le service réel.
/// NextError simule un refus de la base ; ThrowOnRecord et ThrowOnLoad simulent une panne technique.
/// </summary>
public sealed class FakePayments : IPaymentManagement, IOperationalAlerts
{
    private readonly List<OpenReservationDto> _open = new();
    private readonly Dictionary<int, List<PaymentDto>> _payments = new();
    private readonly List<OperationalAlertDto> _alerts = new();
    private int _nextReservationId = 1;
    private int _nextPaymentId = 1;

    public int Calls { get; private set; }
    public PaymentError? NextError { get; set; }
    public Exception? ThrowOnRecord { get; set; }
    public Exception? ThrowOnLoad { get; set; }

    /// <summary>Ajoute une réservation ouverte ; un montant déjà payé crée un paiement d'origine.</summary>
    public OpenReservationDto AddOpenReservation(
        string reference, string customer, string room, DateOnly checkIn, DateOnly checkOut, decimal total, decimal paid = 0m)
    {
        var id = _nextReservationId++;
        var payments = new List<PaymentDto>();
        if (paid > 0m)
        {
            payments.Add(new PaymentDto(_nextPaymentId++, paid, PaymentMethod.Cash, DateTime.UtcNow, null));
        }

        _payments[id] = payments;
        var dto = new OpenReservationDto(id, reference, customer, room, checkIn, checkOut, total, paid);
        _open.Add(dto);
        return dto;
    }

    public void AddAlert(OperationalAlertDto alert) => _alerts.Add(alert);

    public IReadOnlyList<PaymentDto> PaymentsOf(int reservationId)
    {
        if (_payments.TryGetValue(reservationId, out var list))
        {
            return list;
        }

        return Array.Empty<PaymentDto>();
    }

    public Task<IReadOnlyList<OperationalAlertDto>> GetAlertsAsync(int staffUserId, CancellationToken cancellationToken = default)
    {
        Calls++;
        if (ThrowOnLoad is not null)
        {
            throw ThrowOnLoad;
        }

        IReadOnlyList<OperationalAlertDto> list = _alerts.ToList();
        return Task.FromResult(list);
    }

    public Task<IReadOnlyList<OpenReservationDto>> GetOpenReservationsAsync(int staffUserId, CancellationToken cancellationToken = default)
    {
        Calls++;
        if (ThrowOnLoad is not null)
        {
            throw ThrowOnLoad;
        }

        IReadOnlyList<OpenReservationDto> list = _open.OrderBy(r => r.CheckIn).ThenBy(r => r.Id).ToList();
        return Task.FromResult(list);
    }

    public Task<ReservationPaymentsDto?> GetReservationPaymentsAsync(int staffUserId, int reservationId, CancellationToken cancellationToken = default)
    {
        Calls++;
        var reservation = _open.FirstOrDefault(r => r.Id == reservationId);
        ReservationPaymentsDto? dto = reservation is null
            ? null
            : new ReservationPaymentsDto(reservation.Id, reservation.Reference, reservation.TotalAmount, PaymentsOf(reservationId).ToList());
        return Task.FromResult(dto);
    }

    public Task<PaymentResult> RecordPaymentAsync(int staffUserId, int reservationId, RecordPaymentRequest request, CancellationToken cancellationToken = default)
    {
        Calls++;
        if (ThrowOnRecord is not null)
        {
            throw ThrowOnRecord;
        }

        if (NextError is { } error)
        {
            return Task.FromResult(PaymentResult.Failure(error));
        }

        var index = _open.FindIndex(r => r.Id == reservationId);
        if (index < 0)
        {
            return Task.FromResult(PaymentResult.Failure(PaymentError.NotFound));
        }

        if (!PaymentRules.IsValidAmount(request.Amount))
        {
            return Task.FromResult(PaymentResult.Failure(PaymentError.InvalidAmount));
        }

        if (!PaymentRules.IsValidReference(request.Reference))
        {
            return Task.FromResult(PaymentResult.Failure(PaymentError.InvalidReference));
        }

        var reservation = _open[index];
        if (!PaymentRules.IsWithinBalance(request.Amount, reservation.Balance))
        {
            return Task.FromResult(PaymentResult.Failure(PaymentError.AmountExceedsBalance));
        }

        var payment = new PaymentDto(_nextPaymentId++, request.Amount, request.Method, DateTime.UtcNow, request.Reference?.Trim());
        _payments[reservationId].Add(payment);
        _open[index] = reservation with { PaidAmount = reservation.PaidAmount + request.Amount };
        return Task.FromResult(PaymentResult.Success(payment));
    }
}
