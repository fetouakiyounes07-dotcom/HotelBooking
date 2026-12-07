using System.Data;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Accounts;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Infrastructure.Accounts;

/// <summary>
/// Inscription d'un client : le compte (via IUserAccountService, sur le même DbContext) et la fiche Customer liée
/// sont créés dans une même transaction ReadCommitted. L'index unique Users.Email tranche les inscriptions
/// concurrentes avec le même e-mail ; un niveau Serializable n'apporterait que des risques d'interblocage.
/// Logs : identifiants et motif uniquement, jamais d'e-mail, de téléphone ni de mot de passe.
/// </summary>
public sealed class RegistrationService : IRegistrationService
{
    private readonly HotelDbContext _db;
    private readonly IUserAccountService _userAccounts;
    private readonly ILogger<RegistrationService> _logger;

    public RegistrationService(
        HotelDbContext db,
        IUserAccountService userAccounts,
        ILogger<RegistrationService> logger)
    {
        _db = db;
        _userAccounts = userAccounts;
        _logger = logger;
    }

    public async Task<RegisterCustomerResult> RegisterCustomerAsync(
        RegisterCustomerRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var phone = CustomerRules.NormalizePhone(request.Phone);
        if (!CustomerRules.IsValidPhone(phone))
        {
            _logger.LogInformation("Inscription refusée : {Reason}", RegistrationError.InvalidPhone);
            return RegisterCustomerResult.Failure(RegistrationError.InvalidPhone);
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            var created = await _userAccounts.CreateAsync(
                new CreateUserRequest(request.Email, request.Password, request.FirstName, request.LastName, UserRole.Customer),
                cancellationToken);

            if (!created.Succeeded)
            {
                // Pas de commit : la transaction est annulée à sa libération.
                var error = ToRegistrationError(created.Error.Value);
                _logger.LogInformation("Inscription refusée : {Reason}", error);
                return RegisterCustomerResult.Failure(error);
            }

            // Toujours une nouvelle fiche : jamais de rattachement à une fiche existante de même e-mail,
            // l'e-mail n'étant pas vérifié.
            var customer = new Customer
            {
                FirstName = created.User.FirstName,
                LastName = created.User.LastName,
                Email = created.User.Email,
                Phone = phone,
                CreatedAtUtc = created.User.CreatedAtUtc,
                UserId = created.User.Id
            };
            _db.Customers.Add(customer);
            await _db.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "Inscription réussie : compte {UserId}, fiche client {CustomerId}", created.User.Id, customer.Id);
            return RegisterCustomerResult.Success(created.User, customer.Id);
        }
        catch
        {
            // La transaction est annulée : les entités suivies ne reflètent plus la base.
            _db.ChangeTracker.Clear();
            throw;
        }
    }

    private static RegistrationError ToRegistrationError(UserAccountError error) => error switch
    {
        UserAccountError.InvalidEmail => RegistrationError.InvalidEmail,
        UserAccountError.EmailAlreadyUsed => RegistrationError.EmailAlreadyUsed,
        UserAccountError.PasswordTooShort => RegistrationError.PasswordTooShort,
        UserAccountError.PasswordTooLong => RegistrationError.PasswordTooLong,
        UserAccountError.NameRequired => RegistrationError.NameRequired,
        // Le rôle est fixé ici à Customer : ce refus signalerait une erreur de programmation.
        _ => throw new InvalidOperationException($"Refus de création de compte inattendu à l'inscription : {error}.")
    };
}
