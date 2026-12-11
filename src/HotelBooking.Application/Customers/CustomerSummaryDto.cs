namespace HotelBooking.Application.Customers;

/// <summary>Fiche client affichée dans le back-office, en lecture seule.</summary>
public sealed record CustomerSummaryDto(
    int Id,
    string FirstName,
    string LastName,
    string Email,
    string Phone,
    string? Country,
    DateTime CreatedAtUtc,
    int ReservationCount);
