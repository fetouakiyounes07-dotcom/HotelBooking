using HotelBooking.Domain.Common;

namespace HotelBooking.Domain.Entities;

/// <summary>
/// Prestation du spa. Durée et tarif contrôlés par SpaRules (et par des contraintes CHECK en base).
/// Une prestation inactive reste en base mais n'est plus proposée.
/// </summary>
public class SpaService : BaseEntity
{
    public int CategoryId { get; set; }
    public SpaCategory Category { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }
    public bool IsActive { get; set; } = true;
}
