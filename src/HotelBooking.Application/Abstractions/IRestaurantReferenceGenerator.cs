namespace HotelBooking.Application.Abstractions;

/// <summary>Génère la prochaine référence de réservation de table RB-AAAA-NNNN.</summary>
public interface IRestaurantReferenceGenerator
{
    /// <summary>
    /// Prochaine référence libre pour l'année donnée.
    /// Doit être appelée dans la transaction qui insère la réservation, pour qu'aucune autre transaction
    /// ne puisse obtenir la même référence.
    /// </summary>
    Task<string> NextAsync(int year, CancellationToken cancellationToken = default);
}
