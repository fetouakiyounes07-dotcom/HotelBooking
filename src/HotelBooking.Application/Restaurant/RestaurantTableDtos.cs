namespace HotelBooking.Application.Restaurant;

/// <summary>Table du restaurant, vue par le personnel. UpcomingBookingCount : réservations confirmées à venir.</summary>
public sealed record RestaurantTableDto(int Id, string Name, int Capacity, bool IsActive, int UpcomingBookingCount);

/// <summary>Données saisies pour créer ou modifier une table.</summary>
public sealed record RestaurantTableRequest(string Name, int Capacity);

/// <summary>Réservation à venir d'une table. CustomerName ne doit jamais être journalisé.</summary>
public sealed record RestaurantTableBookingDto(
    int Id, string Reference, DateOnly Date, TimeOnly StartTime, int PartySize, string CustomerName);

public enum RestaurantTableError
{
    NotFound,
    InvalidName,
    InvalidCapacity,
    NameAlreadyUsed,
    CapacityBelowUpcomingParty,
    HasUpcomingBookings,
    HasBookings,
    NotAuthorized
}

public sealed record RestaurantTableResult(bool Succeeded, RestaurantTableError? Error, RestaurantTableDto? Table)
{
    public static RestaurantTableResult Success(RestaurantTableDto? table = null) => new(true, null, table);

    public static RestaurantTableResult Failure(RestaurantTableError error) => new(false, error, null);
}
