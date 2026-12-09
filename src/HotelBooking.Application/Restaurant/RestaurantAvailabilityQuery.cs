namespace HotelBooking.Application.Restaurant;

/// <summary>Recherche de tables libres : date, début de créneau (RestaurantRules.SlotStarts) et nombre de personnes.</summary>
public sealed record RestaurantAvailabilityQuery(DateOnly Date, TimeOnly StartTime, int PartySize);
