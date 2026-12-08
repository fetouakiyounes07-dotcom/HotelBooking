namespace HotelBooking.Application.Spa;

/// <summary>
/// Prestation du spa, active ou non, avec sa catégorie : page de la prestation.
/// Price est le tarif courant, indicatif.
/// </summary>
public sealed record SpaServiceDetailDto(
    int Id,
    int CategoryId,
    string CategoryName,
    string Name,
    string? Description,
    int DurationMinutes,
    decimal Price,
    bool IsActive);
