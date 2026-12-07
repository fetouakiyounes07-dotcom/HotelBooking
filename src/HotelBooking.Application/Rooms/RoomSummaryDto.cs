namespace HotelBooking.Application.Rooms;

/// <summary>
/// Résumé d'une chambre et de son type. Une chambre inactive est renvoyée avec IsActive = false :
/// l'appelant décide de l'afficher ou non. PricePerNight est le tarif courant, indicatif.
/// </summary>
public sealed record RoomSummaryDto(
    int RoomId,
    string Number,
    int Floor,
    int RoomTypeId,
    string RoomTypeName,
    string? Description,
    int Capacity,
    decimal PricePerNight,
    bool IsActive);
