namespace HotelBooking.Application.Availability;

/// <summary>Chambre libre. PricePerNight est le tarif courant du type, indicatif : il sera figé à la réservation.</summary>
public sealed record AvailableRoomDto(
    int RoomId,
    string Number,
    int Floor,
    int RoomTypeId,
    string RoomTypeName,
    int Capacity,
    decimal PricePerNight);
