using HotelBooking.Application.Accounts;

namespace HotelBooking.Application.Abstractions;

public interface IRegistrationService
{
    /// <summary>
    /// Inscription d'un client : crée, dans une seule transaction, le compte (rôle Customer, mot de passe haché
    /// par IUserAccountService) et une nouvelle fiche Customer liée par UserId. Une inscription n'est jamais
    /// rattachée à une fiche Customer existante. Les refus métier sont renvoyés dans le résultat, pas en exception.
    /// </summary>
    Task<RegisterCustomerResult> RegisterCustomerAsync(
        RegisterCustomerRequest request,
        CancellationToken cancellationToken = default);
}
