namespace HotelBooking.Application.Spa;

/// <summary>Prestation active du spa. Price est le tarif courant, indicatif.</summary>
public sealed record SpaServiceDto(
    int Id,
    string Name,
    string? Description,
    int DurationMinutes,
    decimal Price);
