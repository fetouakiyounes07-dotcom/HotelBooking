using HotelBooking.Domain.Enums;

namespace HotelBooking.Infrastructure.Exports;

/// <summary>Une réservation telle qu'elle figure dans un export. Le montant est celui figé à la création.</summary>
public sealed record ReservationExportRow(
    string Reference,
    string Client,
    string Room,
    DateOnly CheckIn,
    DateOnly CheckOut,
    ReservationStatus Status,
    decimal TotalAmount);
