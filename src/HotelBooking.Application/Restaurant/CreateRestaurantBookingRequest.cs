namespace HotelBooking.Application.Restaurant;

/// <summary>
/// Demande de réservation de table.
/// TableId est réservé au back-office : le front-office le laisse null et le service attribue la table.
/// </summary>
public sealed record CreateRestaurantBookingRequest(
    int CustomerId,
    DateOnly Date,
    TimeOnly StartTime,
    int PartySize,
    string? Notes = null,
    int? TableId = null);
