namespace HotelBooking.Application.Abstractions;

/// <summary>Génère la prochaine référence de réservation HB-AAAA-NNNN.</summary>
public interface IReferenceGenerator
{
    /// <summary>
    /// Prochaine référence libre pour l'année donnée.
    /// Doit être appelée dans la transaction qui insère la réservation, pour qu'aucune autre transaction
    /// ne puisse obtenir la même référence.
    /// </summary>
    Task<string> NextAsync(int year, CancellationToken cancellationToken = default);
}
