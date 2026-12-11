using System.Linq;
using HotelBooking.Domain.Enums;

namespace HotelBooking.Application.Payments;

/// <summary>Réservation en cours ou à venir, avec ce qui est déjà payé et le solde restant.</summary>
public sealed record OpenReservationDto(
    int Id,
    string Reference,
    string CustomerName,
    string RoomNumber,
    DateOnly CheckIn,
    DateOnly CheckOut,
    decimal TotalAmount,
    decimal PaidAmount)
{
    public decimal Balance => TotalAmount - PaidAmount;
}

public sealed record PaymentDto(int Id, decimal Amount, PaymentMethod Method, DateTime PaidAtUtc, string? Reference);

public sealed record ReservationPaymentsDto(
    int Id,
    string Reference,
    decimal TotalAmount,
    IReadOnlyList<PaymentDto> Payments)
{
    public decimal PaidAmount => Payments.Sum(p => p.Amount);

    public decimal Balance => TotalAmount - PaidAmount;
}

public sealed record RecordPaymentRequest(decimal Amount, PaymentMethod Method, string? Reference);

public enum PaymentError
{
    NotAuthorized,
    NotFound,
    InvalidAmount,
    InvalidReference,
    AmountExceedsBalance,
    ReservationCancelled
}

public sealed record PaymentResult(bool Succeeded, PaymentError? Error, PaymentDto? Payment)
{
    public static PaymentResult Success(PaymentDto payment) => new(true, null, payment);

    public static PaymentResult Failure(PaymentError error) => new(false, error, null);
}
