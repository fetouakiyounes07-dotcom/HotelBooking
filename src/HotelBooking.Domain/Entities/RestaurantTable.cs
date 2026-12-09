using HotelBooking.Domain.Common;

namespace HotelBooking.Domain.Entities;

/// <summary>
/// Table du restaurant. Nom et capacité contrôlés par RestaurantRules (et par des contraintes CHECK en base).
/// Une table qui a reçu des réservations ne se supprime pas : on la désactive.
/// </summary>
public class RestaurantTable : BaseEntity
{
    /// <summary>Nom affiché, de 1 à RestaurantRules.MaxTableNameLength caractères.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Nombre de couverts, entre RestaurantRules.MinTableCapacity et MaxTableCapacity.</summary>
    public int Capacity { get; set; }

    public bool IsActive { get; set; } = true;
}
