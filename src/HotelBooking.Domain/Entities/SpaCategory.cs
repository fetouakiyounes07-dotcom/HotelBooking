using HotelBooking.Domain.Common;

namespace HotelBooking.Domain.Entities;

/// <summary>Catégorie du catalogue du spa (massages, hammams...). SortOrder fixe l'ordre d'affichage.</summary>
public class SpaCategory : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int SortOrder { get; set; }

    public ICollection<SpaService> Services { get; set; } = new List<SpaService>();
}
