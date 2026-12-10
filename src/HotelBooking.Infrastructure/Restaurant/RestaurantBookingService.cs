using HotelBooking.Application.Email;
using System.Data;
using System.Linq.Expressions;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Common;
using HotelBooking.Application.Restaurant;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Infrastructure.Restaurant;

/// <summary>
/// Réservation et annulation de tables. La création vérifie la disponibilité (RestaurantRules.OverlapsSlot)
/// puis insère, dans une même transaction Serializable : aucune insertion concurrente chevauchante, y compris
/// décalée (19:00 et 20:00) que l'index unique filtré ne couvre pas.
/// Création et annulation prennent d'abord un verrou applicatif exclusif unique (sp_getapplock) : elles
/// s'exécutent l'une après l'autre. Sans lui, des transactions sur des tables différentes s'interbloquaient
/// (erreur 1205) sur des verrous de plage partagés (clé suivante de l'index (table, date, début), plage des
/// références de l'année). Une transaction qui attend le verrou ne détient encore aucun verrou de plage.
/// Les journaux ne contiennent que des identifiants (BookingId, TableId, référence), jamais de nom,
/// d'e-mail, de téléphone ni de précisions.
/// </summary>
public sealed class RestaurantBookingService : IRestaurantBookingService
{
    /// <summary>Tentatives au total quand SQL Server signale un interblocage ou un doublon.</summary>
    public const int MaxAttempts = 3;

    private const int SqlDeadlockVictim = 1205;
    private const int SqlUniqueIndexViolation = 2601;
    private const int SqlUniqueConstraintViolation = 2627;

    /// <summary>Ressource du verrou applicatif commun aux créations et annulations de réservations de table.</summary>
    public const string LockResource = "RestaurantBooking";

    /// <summary>Délai d'attente du verrou applicatif, en millisecondes.</summary>
    public const int LockTimeoutMilliseconds = 5000;

    /// <summary>Index unique filtré (table, date, début) : filet de sécurité contre deux débuts identiques.</summary>
    private const string SlotIndexName = "IX_RestaurantBookings_RestaurantTableId_Date_StartTime";

    private readonly HotelDbContext _db;
    private readonly IRestaurantAvailabilityService _availability;
    private readonly IRestaurantReferenceGenerator _referenceGenerator;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<RestaurantBookingService> _logger;
    private readonly IOutboxWriter _outbox;

    public RestaurantBookingService(
        HotelDbContext db,
        IRestaurantAvailabilityService availability,
        IRestaurantReferenceGenerator referenceGenerator,
        TimeProvider timeProvider,
        IOutboxWriter outbox,
        ILogger<RestaurantBookingService> logger)
    {
        _db = db;
        _availability = availability;
        _referenceGenerator = referenceGenerator;
        _timeProvider = timeProvider;
        _outbox = outbox;
        _logger = logger;
    }

    public async Task<CreateRestaurantBookingResult> BookAsync(
        CreateRestaurantBookingRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!RestaurantRules.IsValidSlot(request.StartTime))
        {
            return CreateRestaurantBookingResult.Failure(RestaurantBookingError.InvalidSlot);
        }

        if (request.PartySize < 1)
        {
            return CreateRestaurantBookingResult.Failure(RestaurantBookingError.InvalidPartySize);
        }

        var notes = RestaurantRules.NormalizeNotes(request.Notes);
        if (!RestaurantRules.IsValidNotes(notes))
        {
            return CreateRestaurantBookingResult.Failure(RestaurantBookingError.InvalidNotes);
        }

        var (today, now) = _timeProvider.HotelNow();
        if (!RestaurantRules.IsNotInPast(request.Date, request.StartTime, today, now))
        {
            return CreateRestaurantBookingResult.Failure(RestaurantBookingError.SlotInPast);
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await BookInSerializableTransactionAsync(request, notes, cancellationToken);
            }
            catch (Exception ex) when (attempt < MaxAttempts && IsTransientConflict(ex))
            {
                // La transaction a été annulée : on oublie les entités suivies et on recommence tout,
                // y compris la vérification de disponibilité.
                _db.ChangeTracker.Clear();
                _logger.LogWarning(
                    "Conflit de concurrence (SQL {SqlError}) lors d'une réservation de table, tentative {Attempt}/{MaxAttempts}",
                    SqlErrorNumber(ex), attempt, MaxAttempts);
            }
            catch (Exception ex) when (IsSlotDuplicate(ex))
            {
                // Dernière tentative : le créneau a été pris par une autre transaction.
                _db.ChangeTracker.Clear();
                _logger.LogInformation(
                    "Réservation de table refusée : créneau pris entre-temps (SQL {SqlError})", SqlErrorNumber(ex));
                return CreateRestaurantBookingResult.Failure(request.TableId is null
                    ? RestaurantBookingError.NoTableAvailable
                    : RestaurantBookingError.TableUnavailable);
            }
        }
    }

    public async Task<CancelRestaurantBookingResult> CancelAsync(
        int bookingId,
        int customerId,
        CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await CancelInSerializableTransactionAsync(bookingId, customerId, cancellationToken);
            }
            catch (Exception ex) when (attempt < MaxAttempts && IsTransientConflict(ex))
            {
                _db.ChangeTracker.Clear();
                _logger.LogWarning(
                    "Conflit de concurrence (SQL {SqlError}) lors de l'annulation de la réservation de table {BookingId}, tentative {Attempt}/{MaxAttempts}",
                    SqlErrorNumber(ex), bookingId, attempt, MaxAttempts);
            }
        }
    }

    public async Task<RestaurantBookingDto?> GetByReferenceAsync(
        string reference,
        CancellationToken cancellationToken = default)
    {
        // Référence mal formée : aucune requête en base.
        if (!RestaurantBookingReference.TryParse(reference?.Trim(), out var year, out var sequence))
        {
            return null;
        }

        var normalized = RestaurantBookingReference.Format(year, sequence);
        return await _db.RestaurantBookings.AsNoTracking()
            .Where(b => b.Reference == normalized)
            .Select(ToDto)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public Task<PagedResult<RestaurantBookingDto>> GetByCustomerAsync(
        int customerId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
        => _db.RestaurantBookings.AsNoTracking()
            .Where(b => b.CustomerId == customerId)
            .OrderByDescending(b => b.Date)
            .ThenByDescending(b => b.StartTime)
            .ThenByDescending(b => b.Id)
            .Select(ToDto)
            .ToPagedResultAsync(page, pageSize, cancellationToken);

    /// <summary>Projection commune des lectures, traduite en SQL par EF Core.</summary>
    private static readonly Expression<Func<RestaurantBooking, RestaurantBookingDto>> ToDto = b =>
        new RestaurantBookingDto(
            b.Id,
            b.Reference,
            b.CustomerId,
            b.RestaurantTableId,
            b.RestaurantTable.Name,
            b.Date,
            b.StartTime,
            b.PartySize,
            b.Notes,
            b.Status,
            b.CreatedAtUtc,
            b.CancelledAtUtc);

    private async Task<CancelRestaurantBookingResult> CancelInSerializableTransactionAsync(
        int bookingId,
        int customerId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await AcquireBookingLockAsync("annulation", null, bookingId, cancellationToken);

        var booking = await _db.RestaurantBookings.AsNoTracking()
            .Where(b => b.Id == bookingId && b.CustomerId == customerId)
            .Select(b => new { b.Status, b.Date, b.StartTime })
            .SingleOrDefaultAsync(cancellationToken);

        if (booking is null)
        {
            _logger.LogInformation(
                "Annulation refusée : réservation de table {BookingId} introuvable pour ce client", bookingId);
            return CancelRestaurantBookingResult.Failure(CancelRestaurantBookingError.NotFound);
        }

        if (!RestaurantRules.CanCancel(booking.Status))
        {
            _logger.LogInformation(
                "Annulation refusée : réservation de table {BookingId} au statut {Status}", bookingId, booking.Status);
            return CancelRestaurantBookingResult.Failure(CancelRestaurantBookingError.NotCancellable);
        }

        var (today, now) = _timeProvider.HotelNow();
        if (!RestaurantRules.CanCancelAt(booking.Status, booking.Date, booking.StartTime, today, now))
        {
            _logger.LogInformation(
                "Annulation refusée : délai dépassé pour la réservation de table {BookingId}", bookingId);
            return CancelRestaurantBookingResult.Failure(CancelRestaurantBookingError.DeadlinePassed);
        }

        var cancelledAtUtc = _timeProvider.GetUtcNow().UtcDateTime;

        // Mise à jour conditionnelle et atomique : deux annulations simultanées ne réussissent pas toutes les deux.
        // La ligne est conservée (historique) ; seul le statut change, ce qui libère le créneau.
        var updated = await _db.RestaurantBookings
            .Where(b => b.Id == bookingId && b.CustomerId == customerId && b.Status == RestaurantBookingStatus.Confirmed)
            .ExecuteUpdateAsync(setters => setters
                    .SetProperty(b => b.Status, RestaurantBookingStatus.Cancelled)
                    .SetProperty(b => b.CancelledAtUtc, cancelledAtUtc),
                cancellationToken);

        if (updated != 1)
        {
            _logger.LogInformation(
                "Annulation non appliquée : réservation de table {BookingId} modifiée entre-temps", bookingId);
            return CancelRestaurantBookingResult.Failure(CancelRestaurantBookingError.NotCancellable);
        }

        _outbox.Add(EmailJob.RestaurantBookingCancelled(bookingId));
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation("Réservation de table {BookingId} annulée", bookingId);
        return CancelRestaurantBookingResult.Success(cancelledAtUtc);
    }

    private async Task<CreateRestaurantBookingResult> BookInSerializableTransactionAsync(
        CreateRestaurantBookingRequest request,
        string? notes,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await AcquireBookingLockAsync("création", request.TableId, null, cancellationToken);

        if (!await _db.Customers.AnyAsync(c => c.Id == request.CustomerId, cancellationToken))
        {
            return CreateRestaurantBookingResult.Failure(RestaurantBookingError.CustomerNotFound);
        }

        // Lectures de disponibilité sous Serializable : les verrous de plage empêchent toute insertion
        // concurrente d'une réservation chevauchante sur la table vérifiée jusqu'au commit.
        var choice = request.TableId is { } tableId
            ? await CheckChosenTableAsync(tableId, request, cancellationToken)
            : await FindSmallestFreeTableAsync(request, cancellationToken);

        if (choice.Error is { } error)
        {
            return CreateRestaurantBookingResult.Failure(error);
        }

        var createdAtUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var reference = await _referenceGenerator.NextAsync(createdAtUtc.Year, cancellationToken);

        var booking = new RestaurantBooking
        {
            Reference = reference,
            CustomerId = request.CustomerId,
            RestaurantTableId = choice.TableId,
            Date = request.Date,
            StartTime = request.StartTime,
            PartySize = request.PartySize,
            Notes = notes,
            Status = RestaurantBookingStatus.Confirmed,
            CreatedAtUtc = createdAtUtc
        };

        _db.RestaurantBookings.Add(booking);
        await _db.SaveChangesAsync(cancellationToken);
        _outbox.Add(EmailJob.RestaurantBookingConfirmed(booking.Id));
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Réservation de table {Reference} ({BookingId}) créée sur la table {TableId}",
            booking.Reference, booking.Id, booking.RestaurantTableId);

        return CreateRestaurantBookingResult.Success(new RestaurantBookingDto(
            booking.Id,
            booking.Reference,
            booking.CustomerId,
            booking.RestaurantTableId,
            choice.TableName,
            booking.Date,
            booking.StartTime,
            booking.PartySize,
            booking.Notes,
            booking.Status,
            booking.CreatedAtUtc,
            booking.CancelledAtUtc));
    }

    /// <summary>Table imposée (back-office) : existante, active, assez grande et libre.</summary>
    private async Task<TableChoice> CheckChosenTableAsync(
        int tableId,
        CreateRestaurantBookingRequest request,
        CancellationToken cancellationToken)
    {
        var table = await _db.RestaurantTables.AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == tableId, cancellationToken);

        if (table is null)
        {
            return TableChoice.Refused(RestaurantBookingError.TableNotFound);
        }

        if (!RestaurantRules.CanBeBooked(table))
        {
            return TableChoice.Refused(RestaurantBookingError.TableInactive);
        }

        if (!RestaurantRules.FitsTable(request.PartySize, table.Capacity))
        {
            return TableChoice.Refused(RestaurantBookingError.CapacityExceeded);
        }

        if (!await _availability.IsTableAvailableAsync(tableId, request.Date, request.StartTime, cancellationToken))
        {
            _logger.LogInformation("Réservation de table refusée : table {TableId} indisponible", tableId);
            return TableChoice.Refused(RestaurantBookingError.TableUnavailable);
        }

        return TableChoice.Chosen(table.Id, table.Name);
    }

    /// <summary>Attribution automatique : la plus petite table active assez grande et libre, puis par nom.</summary>
    private async Task<TableChoice> FindSmallestFreeTableAsync(
        CreateRestaurantBookingRequest request,
        CancellationToken cancellationToken)
    {
        var candidates = await _db.RestaurantTables.AsNoTracking()
            .Where(RestaurantRules.IsBookableFor(request.PartySize))
            .OrderBy(t => t.Capacity)
            .ThenBy(t => t.Name)
            .Select(t => new { t.Id, t.Name })
            .ToListAsync(cancellationToken);

        if (candidates.Count == 0)
        {
            return TableChoice.Refused(RestaurantBookingError.NoTableLargeEnough);
        }

        foreach (var candidate in candidates)
        {
            if (await _availability.IsTableAvailableAsync(candidate.Id, request.Date, request.StartTime, cancellationToken))
            {
                return TableChoice.Chosen(candidate.Id, candidate.Name);
            }
        }

        _logger.LogInformation("Réservation de table refusée : aucune table libre assez grande");
        return TableChoice.Refused(RestaurantBookingError.NoTableAvailable);
    }

    /// <summary>
    /// Première instruction de la transaction : verrou applicatif exclusif, libéré au commit ou à l'annulation
    /// de la transaction. Délai dépassé : exception explicite, journalisée avec les seuls identifiants.
    /// </summary>
    private async Task AcquireBookingLockAsync(
        string operation, int? tableId, int? bookingId, CancellationToken cancellationToken)
    {
        var result = new SqlParameter("@result", SqlDbType.Int) { Direction = ParameterDirection.Output };
        await _db.Database.ExecuteSqlRawAsync(
            "EXEC @result = sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = @timeout;",
            new object[]
            {
                result,
                new SqlParameter("@resource", SqlDbType.NVarChar, 255) { Value = LockResource },
                new SqlParameter("@timeout", SqlDbType.Int) { Value = LockTimeoutMilliseconds }
            },
            cancellationToken);

        // 0 : accordé immédiatement ; 1 : accordé après attente ; négatif : refusé.
        var code = (int)result.Value;
        if (code >= 0)
        {
            return;
        }

        _logger.LogError(
            "Verrou {LockResource} non obtenu (code {LockResult}, délai {LockTimeoutMs} ms) : {Operation}, table {TableId}, réservation {BookingId}",
            LockResource, code, LockTimeoutMilliseconds, operation, tableId, bookingId);

        if (code == -1)
        {
            throw new RestaurantBookingLockTimeoutException(LockTimeoutMilliseconds);
        }

        throw new InvalidOperationException($"sp_getapplock a renvoyé le code {code} pour le verrou {LockResource}.");
    }

    /// <summary>Interblocage (victime désignée) ou doublon : la transaction entière peut être rejouée.</summary>
    private static bool IsTransientConflict(Exception exception)
        => SqlErrorNumber(exception) is SqlDeadlockVictim or SqlUniqueIndexViolation or SqlUniqueConstraintViolation;

    /// <summary>Doublon sur l'index (table, date, début) : le créneau est pris.</summary>
    private static bool IsSlotDuplicate(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException { Number: SqlUniqueIndexViolation or SqlUniqueConstraintViolation } sqlException)
            {
                return sqlException.Message.Contains(SlotIndexName, StringComparison.Ordinal);
            }
        }

        return false;
    }

    private static int? SqlErrorNumber(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sqlException)
            {
                return sqlException.Number;
            }
        }

        return null;
    }

    private readonly record struct TableChoice(int TableId, string TableName, RestaurantBookingError? Error)
    {
        public static TableChoice Chosen(int tableId, string tableName) => new(tableId, tableName, null);

        public static TableChoice Refused(RestaurantBookingError error) => new(0, string.Empty, error);
    }
}
