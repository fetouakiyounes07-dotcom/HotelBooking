using HotelBooking.Application.Spa;

namespace HotelBooking.Web.Models.Spa;

/// <summary>Page d'une catégorie du spa : la catégorie et les autres catégories, pour la navigation.</summary>
public sealed record SpaCategoryViewModel(SpaCategoryDto Category, IReadOnlyList<SpaCategoryDto> OtherCategories);
