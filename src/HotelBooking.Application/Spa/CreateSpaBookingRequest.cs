namespace HotelBooking.Application.Spa;

/// <summary>Demande de soin à enregistrer pour le client <paramref name="CustomerId"/>.</summary>
public sealed record CreateSpaBookingRequest(
    int CustomerId,
    int SpaServiceId,
    DateOnly RequestedDate,
    TimeOnly RequestedTime,
    string? Notes);
