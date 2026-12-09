using HotelBooking.Domain.Enums;

namespace HotelBooking.Application.Restaurant;

/// <summary>Réservation de table en lecture. Fin du créneau : RestaurantRules.SlotEnd(StartTime).</summary>
public sealed record RestaurantBookingDto(
    int Id,
    string Reference,
    int CustomerId,
    int TableId,
    string TableName,
    DateOnly Date,
    TimeOnly StartTime,
    int PartySize,
    string? Notes,
    RestaurantBookingStatus Status,
    DateTime CreatedAtUtc,
    DateTime? CancelledAtUtc);
