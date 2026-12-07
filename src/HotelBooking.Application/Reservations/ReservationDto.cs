using HotelBooking.Domain.Enums;

namespace HotelBooking.Application.Reservations;

/// <summary>Réservation en lecture. NightlyPrice et TotalAmount sont les montants figés, jamais recalculés.</summary>
public sealed record ReservationDto(
    int Id,
    string Reference,
    int CustomerId,
    int RoomId,
    string RoomNumber,
    DateOnly CheckIn,
    DateOnly CheckOut,
    int Adults,
    int Children,
    ReservationStatus Status,
    decimal NightlyPrice,
    decimal TotalAmount,
    DateTime CreatedAtUtc);
