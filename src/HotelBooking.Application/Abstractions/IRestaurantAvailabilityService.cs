using HotelBooking.Application.Restaurant;

namespace HotelBooking.Application.Abstractions;

/// <summary>Disponibilité des tables du restaurant, calculée en base.</summary>
public interface IRestaurantAvailabilityService
{
    /// <summary>
    /// Tables actives, assez grandes et libres pour la date, le créneau et le nombre de personnes demandés,
    /// de la plus petite à la plus grande (puis par nom). Refuse un créneau invalide ou passé.
    /// </summary>
    Task<RestaurantAvailabilityResult> GetAvailableTablesAsync(
        RestaurantAvailabilityQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Aucune réservation occupante de la table ne chevauche le créneau. Appelée dans la transaction
    /// Serializable de la réservation : elle lit dans cette transaction (même DbContext).
    /// </summary>
    Task<bool> IsTableAvailableAsync(
        int tableId,
        DateOnly date,
        TimeOnly start,
        CancellationToken cancellationToken = default);
}
