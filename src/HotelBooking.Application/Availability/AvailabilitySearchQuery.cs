namespace HotelBooking.Application.Availability;

/// <summary>Recherche de chambres libres sur [CheckIn, CheckOut) pour un nombre total d'occupants.</summary>
public sealed record AvailabilitySearchQuery(
    DateOnly CheckIn,
    DateOnly CheckOut,
    int Guests = 1,
    int? RoomTypeId = null,
    int Page = 1,
    int PageSize = 20);
