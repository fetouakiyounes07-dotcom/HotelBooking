using HotelBooking.Domain.Enums;

namespace HotelBooking.Infrastructure.Vouchers;

/// <summary>Données figées d'un bon de réservation, prêtes à être mises en page (sans accès à la base).</summary>
public sealed record ReservationVoucherData(
    string Reference,
    string GuestName,
    string RoomNumber,
    string RoomTypeName,
    DateOnly CheckIn,
    DateOnly CheckOut,
    int Adults,
    int Children,
    decimal NightlyPrice,
    decimal TotalAmount,
    ReservationStatus Status,
    byte[] QrCodePng);
