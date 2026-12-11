using HotelBooking.Domain.Enums;

namespace HotelBooking.Application.Reservations;

/// <summary>Réservation vue par le back-office : client, chambre et montant figé.</summary>
public sealed record ReservationListItemDto(
    int Id,
    string Reference,
    string CustomerName,
    string RoomNumber,
    DateOnly CheckIn,
    DateOnly CheckOut,
    ReservationStatus Status,
    decimal TotalAmount);
