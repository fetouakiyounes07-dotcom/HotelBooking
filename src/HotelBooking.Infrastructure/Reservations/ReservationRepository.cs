using HotelBooking.Application.Email;
﻿using System.Data;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Common;
using HotelBooking.Application.Reservations;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Infrastructure.Reservations;

public sealed class ReservationRepository : IReservationRepository
{
    /// <summary>Tentatives au total quand SQL Server désigne la transaction comme victime d'un interblocage.</summary>
    public const int MaxAttempts = 3;

    private const int SqlDeadlockVictim = 1205;
    private const int SqlUniqueIndexViolation = 2601;
    private const int SqlUniqueConstraintViolation = 2627;

    /// <summary>Verrou applicatif sérialisant les créations de réservations de chambres.</summary>
    private const string CreationLockResource = "ReservationBooking";
    private const int CreationLockTimeoutMilliseconds = 5000;

    private readonly HotelDbContext _db;
    private readonly IAvailabilityService _availability;
    private readonly IReferenceGenerator _referenceGenerator;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ReservationRepository> _logger;
    private readonly IOutboxWriter _outbox;

    public ReservationRepository(
        HotelDbContext db,
        IAvailabilityService availability,
        IReferenceGenerator referenceGenerator,
        TimeProvider timeProvider,
        IOutboxWriter outbox,
        ILogger<ReservationRepository> logger)
    {
        _db = db;
        _availability = availability;
        _referenceGenerator = referenceGenerator;
        _timeProvider = timeProvider;
        _outbox = outbox;
        _logger = logger;
    }

    public async Task<CreateReservationResult> CreateAsync(
        CreateReservationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!ReservationRules.IsValidStay(request.CheckIn, request.CheckOut))
        {
            return CreateReservationResult.Failure(ReservationError.InvalidStay);
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await CreateInSerializableTransactionAsync(request, cancellationToken);
            }
            catch (Exception ex) when (attempt < MaxAttempts && IsTransientConflict(ex))
            {
                // La transaction a été annulée : on oublie les entités suivies et on recommence tout,
                // y compris la vérification de disponibilité.
                _db.ChangeTracker.Clear();
                _logger.LogWarning(
                    "Conflit de concurrence (SQL {SqlError}) lors de la création d'une réservation pour la chambre {RoomId}, tentative {Attempt}/{MaxAttempts}",
                    SqlErrorNumber(ex), request.RoomId, attempt, MaxAttempts);
            }
        }
    }

    public Task<ReservationDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => _db.Reservations.AsNoTracking()
            .Where(r => r.Id == id)
            .Select(ToDto)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<ReservationDto?> GetByReferenceAsync(string reference, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reference);
        var normalized = reference.Trim().ToUpperInvariant();

        return _db.Reservations.AsNoTracking()
            .Where(r => r.Reference == normalized)
            .Select(ToDto)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public Task<PagedResult<ReservationDto>> GetByCustomerAsync(
        int customerId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
        => _db.Reservations.AsNoTracking()
            .Where(r => r.CustomerId == customerId)
            .OrderByDescending(r => r.CheckIn)
            .ThenByDescending(r => r.Id)
            .Select(ToDto)
            .ToPagedResultAsync(page, pageSize, cancellationToken);

    public Task<ReservationDto?> GetNextForCustomerAsync(
        int customerId,
        DateOnly today,
        CancellationToken cancellationToken = default)
        => _db.Reservations.AsNoTracking()
            .Where(r => r.CustomerId == customerId)
            .Where(r => ReservationRules.OccupyingStatuses.Contains(r.Status))
            .Where(ReservationRules.IsCurrentOrUpcoming(today))
            .OrderBy(r => r.CheckIn)
            .ThenBy(r => r.Id)
            .Select(ToDto)
            .FirstOrDefaultAsync(cancellationToken);

    private async Task AcquireCreationLockAsync(int roomId, CancellationToken cancellationToken)
    {
        var result = new SqlParameter("@result", SqlDbType.Int) { Direction = ParameterDirection.Output };
        await _db.Database.ExecuteSqlRawAsync(
            "EXEC @result = sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = @timeout;",
            new object[]
            {
                result,
                new SqlParameter("@resource", SqlDbType.NVarChar, 255) { Value = CreationLockResource },
                new SqlParameter("@timeout", SqlDbType.Int) { Value = CreationLockTimeoutMilliseconds }
            },
            cancellationToken);

        // 0 : accordé immédiatement ; 1 : accordé après attente ; négatif : refusé.
        var code = (int)result.Value;
        if (code >= 0)
        {
            return;
        }

        _logger.LogError(
            "Verrou {LockResource} non obtenu (code {LockResult}, délai {LockTimeoutMs} ms) : création, chambre {RoomId}",
            CreationLockResource, code, CreationLockTimeoutMilliseconds, roomId);

        throw new InvalidOperationException(
            $"Création de réservation impossible : le verrou {CreationLockResource} n'a pas été obtenu.");
    }

    private async Task<CreateReservationResult> CreateInSerializableTransactionAsync(
        CreateReservationRequest request,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        // Première instruction après l'ouverture : verrou applicatif, libéré au commit ou à l'annulation.
        // Sans lui, des créations sur des chambres différentes s'interbloquent sur les verrous de plage partagés
        // (lecture du maximum des références). Poser le verrou après la disponibilité provoque un interblocage.
        await AcquireCreationLockAsync(request.RoomId, cancellationToken);

        var room = await _db.Rooms
            .Where(r => r.Id == request.RoomId)
            .Select(r => new { r.IsActive, r.Number, r.RoomType.Capacity, r.RoomType.PricePerNight })
            .SingleOrDefaultAsync(cancellationToken);

        if (room is null)
        {
            return CreateReservationResult.Failure(ReservationError.RoomNotFound);
        }

        if (!room.IsActive)
        {
            return CreateReservationResult.Failure(ReservationError.RoomInactive);
        }

        if (!ReservationRules.FitsCapacity(request.Adults, request.Children, room.Capacity))
        {
            return CreateReservationResult.Failure(ReservationError.CapacityExceeded);
        }

        if (!await _db.Customers.AnyAsync(c => c.Id == request.CustomerId, cancellationToken))
        {
            return CreateReservationResult.Failure(ReservationError.CustomerNotFound);
        }

        // Lecture sous Serializable : les verrous de plage empêchent toute insertion concurrente
        // d'une réservation ou d'un blocage chevauchant jusqu'au commit.
        if (!await _availability.IsRoomAvailableAsync(request.RoomId, request.CheckIn, request.CheckOut, null, cancellationToken))
        {
            _logger.LogInformation(
                "Réservation refusée : chambre {RoomId} indisponible du {CheckIn} au {CheckOut}",
                request.RoomId, request.CheckIn, request.CheckOut);
            return CreateReservationResult.Failure(ReservationError.RoomUnavailable);
        }

        var createdAtUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var reference = await _referenceGenerator.NextAsync(createdAtUtc.Year, cancellationToken);

        var reservation = new Reservation
        {
            Reference = reference,
            CustomerId = request.CustomerId,
            RoomId = request.RoomId,
            CheckIn = request.CheckIn,
            CheckOut = request.CheckOut,
            Adults = request.Adults,
            Children = request.Children,
            Status = ReservationStatus.Pending,
            // Tarifs figés : lus une seule fois ici, jamais recalculés ensuite.
            NightlyPrice = room.PricePerNight,
            TotalAmount = ReservationRules.ComputeTotal(room.PricePerNight, request.CheckIn, request.CheckOut),
            CreatedAtUtc = createdAtUtc
        };

        _db.Reservations.Add(reservation);
        await _db.SaveChangesAsync(cancellationToken);
        // E-mail de confirmation dans la même transaction : il existe si et seulement si la réservation existe.
        _outbox.Add(EmailJob.ReservationConfirmation(reservation.Id));
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Réservation {Reference} créée pour la chambre {RoomId} du {CheckIn} au {CheckOut}",
            reservation.Reference, reservation.RoomId, reservation.CheckIn, reservation.CheckOut);

        return CreateReservationResult.Success(new ReservationDto(
            reservation.Id,
            reservation.Reference,
            reservation.CustomerId,
            reservation.RoomId,
            room.Number,
            reservation.CheckIn,
            reservation.CheckOut,
            reservation.Adults,
            reservation.Children,
            reservation.Status,
            reservation.NightlyPrice,
            reservation.TotalAmount,
            reservation.CreatedAtUtc));
    }

    private static readonly System.Linq.Expressions.Expression<Func<Reservation, ReservationDto>> ToDto =
        r => new ReservationDto(
            r.Id,
            r.Reference,
            r.CustomerId,
            r.RoomId,
            r.Room.Number,
            r.CheckIn,
            r.CheckOut,
            r.Adults,
            r.Children,
            r.Status,
            r.NightlyPrice,
            r.TotalAmount,
            r.CreatedAtUtc);

    /// <summary>Interblocage (victime désignée) ou doublon de référence : la transaction entière peut être rejouée.</summary>
    private static bool IsTransientConflict(Exception exception)
        => SqlErrorNumber(exception) is SqlDeadlockVictim or SqlUniqueIndexViolation or SqlUniqueConstraintViolation;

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
}
