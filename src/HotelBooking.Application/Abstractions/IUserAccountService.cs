using HotelBooking.Application.Accounts;

namespace HotelBooking.Application.Abstractions;

public interface IUserAccountService
{
    /// <summary>
    /// Crée un compte : e-mail normalisé et unique, mot de passe haché, rôle obligatoire.
    /// Les refus métier sont renvoyés dans le résultat, pas en exception.
    /// </summary>
    Task<CreateUserResult> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Vérifie un couple e-mail / mot de passe. Un compte inconnu, inactif ou un mot de passe faux
    /// donnent le même échec, sans préciser la cause.
    /// </summary>
    Task<VerifyPasswordResult> VerifyPasswordAsync(string email, string password, CancellationToken cancellationToken = default);
}
