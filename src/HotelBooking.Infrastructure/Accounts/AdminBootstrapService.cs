using System.Data;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Accounts;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Infrastructure.Accounts;

/// <summary>
/// Création du premier administrateur. Le contrôle d'existence et la création se font dans une même
/// transaction Serializable, sur le DbContext partagé avec IUserAccountService.
/// Logs : identifiant et motif uniquement, jamais d'e-mail ni de mot de passe.
/// </summary>
public sealed class AdminBootstrapService : IAdminBootstrapService
{
    /// <summary>Tentatives au total quand SQL Server désigne la transaction comme victime d'un interblocage.</summary>
    public const int MaxAttempts = 3;

    private const int SqlDeadlockVictim = 1205;

    private readonly HotelDbContext _db;
    private readonly IUserAccountService _userAccounts;
    private readonly ILogger<AdminBootstrapService> _logger;

    public AdminBootstrapService(
        HotelDbContext db,
        IUserAccountService userAccounts,
        ILogger<AdminBootstrapService> logger)
    {
        _db = db;
        _userAccounts = userAccounts;
        _logger = logger;
    }

    public async Task<CreateFirstAdminResult> CreateFirstAdminAsync(
        string email,
        string password,
        string firstName,
        string lastName,
        CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await CreateInSerializableTransactionAsync(email, password, firstName, lastName, cancellationToken);
            }
            catch (Exception ex) when (attempt < MaxAttempts && IsDeadlock(ex))
            {
                // Deux créations concurrentes : la victime recommence tout, y compris le contrôle d'existence,
                // et verra alors l'administrateur créé par l'autre.
                _db.ChangeTracker.Clear();
                _logger.LogWarning(
                    "Interblocage lors de la création du premier administrateur, tentative {Attempt}/{MaxAttempts}",
                    attempt, MaxAttempts);
            }
        }
    }

    private async Task<CreateFirstAdminResult> CreateInSerializableTransactionAsync(
        string email,
        string password,
        string firstName,
        string lastName,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        // Lecture sous Serializable : le verrou de plage empêche l'insertion concurrente d'un autre Admin jusqu'au commit.
        if (await _db.Users.AnyAsync(u => u.Role == UserRole.Admin, cancellationToken))
        {
            _logger.LogInformation("Création du premier administrateur refusée : un administrateur existe déjà");
            return CreateFirstAdminResult.AlreadyExists();
        }

        var created = await _userAccounts.CreateAsync(
            new CreateUserRequest(email, password, firstName, lastName, UserRole.Admin),
            cancellationToken);

        if (!created.Succeeded)
        {
            // Pas de commit : la transaction est annulée à sa libération.
            _logger.LogInformation("Création du premier administrateur refusée : {Reason}", created.Error);
            return CreateFirstAdminResult.Failed(created.Error.Value);
        }

        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation("Premier administrateur créé : compte {UserId}", created.User.Id);
        return CreateFirstAdminResult.Created(created.User);
    }

    private static bool IsDeadlock(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException { Number: SqlDeadlockVictim })
            {
                return true;
            }
        }

        return false;
    }
}
