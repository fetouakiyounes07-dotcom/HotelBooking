namespace HotelBooking.Application.Rooms;

/// <summary>Type de chambre. PricePerNight est le tarif courant, indicatif : il sera figé à la réservation.</summary>
public sealed record RoomTypeDto(
    int Id,
    string Name,
    int Capacity,
    decimal PricePerNight);
