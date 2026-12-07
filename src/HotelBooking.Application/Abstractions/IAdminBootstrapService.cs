using HotelBooking.Application.Accounts;

namespace HotelBooking.Application.Abstractions;

public interface IAdminBootstrapService
{
    /// <summary>
    /// Crée le premier administrateur, seulement si aucun compte de rôle Admin n'existe.
    /// Le contrôle « un admin existe déjà » précède la validation des données du compte.
    /// Les refus sont renvoyés dans le résultat, pas en exception.
    /// </summary>
    Task<CreateFirstAdminResult> CreateFirstAdminAsync(
        string email,
        string password,
        string firstName,
        string lastName,
        CancellationToken cancellationToken = default);
}
