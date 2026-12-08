using HotelBooking.Application.Spa;

namespace HotelBooking.Application.Abstractions;

/// <summary>Lecture du catalogue du spa (sans réservation).</summary>
public interface ISpaCatalog
{
    /// <summary>
    /// Toutes les catégories, triées par SortOrder puis par nom, chacune avec ses seules prestations
    /// actives, triées par nom. Une catégorie sans prestation active est renvoyée avec une liste vide.
    /// </summary>
    Task<IReadOnlyList<SpaCategoryDto>> GetCategoriesAsync(CancellationToken cancellationToken = default);
}
