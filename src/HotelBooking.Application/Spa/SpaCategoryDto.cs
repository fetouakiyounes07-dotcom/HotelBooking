namespace HotelBooking.Application.Spa;

/// <summary>Catégorie du spa avec ses prestations actives, triées par nom.</summary>
public sealed record SpaCategoryDto(
    int Id,
    string Name,
    string? Description,
    int SortOrder,
    IReadOnlyList<SpaServiceDto> Services);
