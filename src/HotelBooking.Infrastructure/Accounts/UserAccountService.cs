using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Accounts;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Infrastructure.Accounts;

/// <summary>
/// Comptes utilisateurs. Les mots de passe sont hachés et vérifiés par PasswordHasher&lt;User&gt; uniquement.
/// Les logs ne contiennent ni e-mail, ni mot de passe, ni hash : seulement l'identifiant et le motif.
/// </summary>
public sealed class UserAccountService : IUserAccountService
{
    private const int MaxNameLength = 100;
    private const int SqlUniqueIndexViolation = 2601;
    private const int SqlUniqueConstraintViolation = 2627;

    private readonly HotelDbContext _db;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<UserAccountService> _logger;
    private readonly Lazy<string> _dummyHash;

    public UserAccountService(
        HotelDbContext db,
        IPasswordHasher<User> passwordHasher,
        TimeProvider timeProvider,
        ILogger<UserAccountService> logger)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _timeProvider = timeProvider;
        _logger = logger;

        // Hash factice vérifié quand l'e-mail est inconnu : le temps de réponse ne révèle pas l'existence du compte.
        _dummyHash = new Lazy<string>(() => _passwordHasher.HashPassword(new User(), Guid.NewGuid().ToString("N")));
    }

    public async Task<CreateUserResult> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var email = UserAccountRules.NormalizeEmail(request.Email);
        var firstName = (request.FirstName ?? string.Empty).Trim();
        var lastName = (request.LastName ?? string.Empty).Trim();

        var validationError = Validate(email, request.Password, firstName, lastName, request);
        if (validationError is { } error)
        {
            _logger.LogInformation("Création de compte refusée : {Reason}", error);
            return CreateUserResult.Failure(error);
        }

        if (await _db.Users.AnyAsync(u => u.Email == email, cancellationToken))
        {
            _logger.LogInformation("Création de compte refusée : {Reason}", UserAccountError.EmailAlreadyUsed);
            return CreateUserResult.Failure(UserAccountError.EmailAlreadyUsed);
        }

        var user = new User
        {
            Email = email,
            FirstName = firstName,
            LastName = lastName,
            Role = request.Role!.Value,
            IsActive = true,
            CreatedAtUtc = _timeProvider.GetUtcNow().UtcDateTime
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

        _db.Users.Add(user);
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            // Création concurrente avec le même e-mail : l'index unique Users.Email tranche.
            _db.Entry(user).State = EntityState.Detached;
            _logger.LogInformation("Création de compte refusée : {Reason} (création concurrente)", UserAccountError.EmailAlreadyUsed);
            return CreateUserResult.Failure(UserAccountError.EmailAlreadyUsed);
        }

        _logger.LogInformation("Compte {UserId} créé avec le rôle {Role}", user.Id, user.Role);
        return CreateUserResult.Success(ToDto(user));
    }

    public async Task<VerifyPasswordResult> VerifyPasswordAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        var normalized = UserAccountRules.NormalizeEmail(email);

        // Pas de hachage sur une entrée hors limites (vide ou démesurée) : refus immédiat.
        if (normalized.Length == 0 || string.IsNullOrEmpty(password) || password.Length > UserAccountRules.MaxPasswordLength)
        {
            return VerifyPasswordResult.Failed();
        }

        var user = await _db.Users.SingleOrDefaultAsync(u => u.Email == normalized, cancellationToken);
        if (user is null)
        {
            _passwordHasher.VerifyHashedPassword(new User(), _dummyHash.Value, password);
            _logger.LogInformation("Vérification de mot de passe refusée : compte inconnu");
            return VerifyPasswordResult.Failed();
        }

        var verification = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (verification == PasswordVerificationResult.Failed)
        {
            _logger.LogInformation("Vérification de mot de passe refusée pour le compte {UserId}", user.Id);
            return VerifyPasswordResult.Failed();
        }

        if (!user.IsActive)
        {
            _logger.LogInformation("Vérification de mot de passe refusée : compte {UserId} inactif", user.Id);
            return VerifyPasswordResult.Failed();
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = _passwordHasher.HashPassword(user, password);
            await _db.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Hash du compte {UserId} mis à jour vers le format courant", user.Id);
        }

        return VerifyPasswordResult.Success(ToDto(user));
    }

    private static UserAccountError? Validate(
        string email, string? password, string firstName, string lastName, CreateUserRequest request)
    {
        if (!UserAccountRules.IsValidEmail(email))
        {
            return UserAccountError.InvalidEmail;
        }

        if (!UserAccountRules.IsValidPassword(password))
        {
            return password is not null && password.Length > UserAccountRules.MaxPasswordLength
                ? UserAccountError.PasswordTooLong
                : UserAccountError.PasswordTooShort;
        }

        if (!UserAccountRules.IsValidRole(request.Role))
        {
            return UserAccountError.RoleRequired;
        }

        if (firstName.Length == 0 || lastName.Length == 0
            || firstName.Length > MaxNameLength || lastName.Length > MaxNameLength)
        {
            return UserAccountError.NameRequired;
        }

        return null;
    }

    private static UserDto ToDto(User user)
        => new(user.Id, user.Email, user.FirstName, user.LastName, user.Role, user.IsActive, user.CreatedAtUtc);

    private static bool IsUniqueViolation(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException { Number: SqlUniqueIndexViolation or SqlUniqueConstraintViolation })
            {
                return true;
            }
        }

        return false;
    }
}
