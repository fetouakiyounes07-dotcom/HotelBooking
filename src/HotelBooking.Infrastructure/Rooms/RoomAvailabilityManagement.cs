using System.Data;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Common;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Persistence;
using HotelBooking.Infrastructure.Reservations;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Infrastructure.Rooms;

/// <summary>
/// Activation des chambres et blocages, réservés aux Admin actifs. Les opérations qui pourraient créer un conflit
/// avec une réservation (désactivation, nouveau blocage) prennent le même verrou applicatif que la création de
/// réservation, dans une transaction Serializable : deux écritures ne peuvent pas se croiser.
/// « À venir » = date de fin après aujourd'hui (date locale de l'hôtel). Journaux : identifiants uniquement.
/// </summary>
public sealed class RoomAvailabilityManagement : IRoomAvailabilityManagement
{
    public const int LockTimeoutMilliseconds = 5000;

    private readonly HotelDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<RoomAvailabilityManagement> _logger;

    public RoomAvailabilityManagement(HotelDbContext db, TimeProvider timeProvider, ILogger<RoomAvailabilityManagement> logger)
    {
        _db = db;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<IReadOnlyList<RoomAdminDto>> GetRoomsAsync(
        int staffUserId, CancellationToken cancellationToken = default)
    {
        if (!await IsAdministratorAsync(staffUserId, cancellationToken))
        {
            return Array.Empty<RoomAdminDto>();
        }

        var today = _timeProvider.HotelToday();
        return await _db.Rooms.AsNoTracking()
            .OrderBy(r => r.Number)
            .ThenBy(r => r.Id)
            .Select(r => new RoomAdminDto(
                r.Id,
                r.Number,
                r.Floor,
                r.RoomType.Name,
                r.IsActive,
                _db.Reservations.Count(x =>
                    x.RoomId == r.Id
                    && x.CheckOut > today
                    && ReservationRules.OccupyingStatuses.Contains(x.Status)),
                _db.RoomBlocks.Count(b => b.RoomId == r.Id && b.EndDate > today)))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RoomBlockDto>> GetBlocksAsync(
        int staffUserId, int roomId, CancellationToken cancellationToken = default)
    {
        if (!await IsAdministratorAsync(staffUserId, cancellationToken))
        {
            return Array.Empty<RoomBlockDto>();
        }

        var today = _timeProvider.HotelToday();
        return await _db.RoomBlocks.AsNoTracking()
            .Where(b => b.RoomId == roomId && b.EndDate > today)
            .OrderBy(b => b.StartDate)
            .ThenBy(b => b.Id)
            .Select(b => new RoomBlockDto(b.Id, b.RoomId, b.StartDate, b.EndDate, b.Reason))
            .ToListAsync(cancellationToken);
    }

    public async Task<RoomAvailabilityResult> SetActiveAsync(
        int staffUserId, int roomId, bool isActive, CancellationToken cancellationToken = default)
    {
        if (!await IsAdministratorAsync(staffUserId, cancellationToken))
        {
            return RoomAvailabilityResult.Failure(RoomAvailabilityError.NotAuthorized);
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await AcquireLockAsync(cancellationToken);

        var room = await _db.Rooms.FirstOrDefaultAsync(r => r.Id == roomId, cancellationToken);
        if (room is null)
        {
            return RoomAvailabilityResult.Failure(RoomAvailabilityError.NotFound);
        }

        if (!isActive && await HasUpcomingReservationsAsync(roomId, _timeProvider.HotelToday(), cancellationToken))
        {
            _logger.LogInformation("Désactivation refusée : chambre {RoomId} avec des réservations à venir", roomId);
            return RoomAvailabilityResult.Failure(RoomAvailabilityError.HasUpcomingReservations);
        }

        if (room.IsActive != isActive)
        {
            room.IsActive = isActive;
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            _logger.LogInformation(
                "Chambre {RoomId} {State} par le compte {UserId}", roomId, isActive ? "activée" : "désactivée", staffUserId);
        }

        return RoomAvailabilityResult.Success();
    }

    public async Task<RoomAvailabilityResult> AddBlockAsync(
        int staffUserId, int roomId, RoomBlockRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await IsAdministratorAsync(staffUserId, cancellationToken))
        {
            return RoomAvailabilityResult.Failure(RoomAvailabilityError.NotAuthorized);
        }

        if (!RoomBlockRules.IsValidPeriod(request.StartDate, request.EndDate))
        {
            return RoomAvailabilityResult.Failure(RoomAvailabilityError.InvalidPeriod);
        }

        if (!RoomBlockRules.IsValidReason(request.Reason))
        {
            return RoomAvailabilityResult.Failure(RoomAvailabilityError.InvalidReason);
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await AcquireLockAsync(cancellationToken);

        if (!await _db.Rooms.AnyAsync(r => r.Id == roomId, cancellationToken))
        {
            return RoomAvailabilityResult.Failure(RoomAvailabilityError.NotFound);
        }

        var occupied = await _db.Reservations
            .Where(r => r.RoomId == roomId)
            .Where(ReservationRules.OverlapsStay(request.StartDate, request.EndDate))
            .Where(r => ReservationRules.OccupyingStatuses.Contains(r.Status))
            .AnyAsync(cancellationToken);
        if (occupied)
        {
            _logger.LogInformation("Blocage refusé : chambre {RoomId} occupée sur la période", roomId);
            return RoomAvailabilityResult.Failure(RoomAvailabilityError.ReservationsOverlap);
        }

        var blocked = await _db.RoomBlocks
            .Where(b => b.RoomId == roomId)
            .Where(ReservationRules.BlockOverlapsStay(request.StartDate, request.EndDate))
            .AnyAsync(cancellationToken);
        if (blocked)
        {
            return RoomAvailabilityResult.Failure(RoomAvailabilityError.BlockOverlaps);
        }

        var block = new RoomBlock
        {
            RoomId = roomId,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            Reason = RoomBlockRules.NormalizeReason(request.Reason)
        };
        _db.RoomBlocks.Add(block);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Blocage {RoomBlockId} ajouté sur la chambre {RoomId} par le compte {UserId}", block.Id, roomId, staffUserId);
        return RoomAvailabilityResult.Success(new RoomBlockDto(block.Id, roomId, block.StartDate, block.EndDate, block.Reason));
    }

    public async Task<RoomAvailabilityResult> RemoveBlockAsync(
        int staffUserId, int blockId, CancellationToken cancellationToken = default)
    {
        if (!await IsAdministratorAsync(staffUserId, cancellationToken))
        {
            return RoomAvailabilityResult.Failure(RoomAvailabilityError.NotAuthorized);
        }

        var block = await _db.RoomBlocks.FirstOrDefaultAsync(b => b.Id == blockId, cancellationToken);
        if (block is null)
        {
            return RoomAvailabilityResult.Failure(RoomAvailabilityError.NotFound);
        }

        if (!RoomBlockRules.CanRemove(block.EndDate, _timeProvider.HotelToday()))
        {
            return RoomAvailabilityResult.Failure(RoomAvailabilityError.BlockAlreadyEnded);
        }

        _db.RoomBlocks.Remove(block);
        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Blocage {RoomBlockId} supprimé par le compte {UserId}", blockId, staffUserId);
        return RoomAvailabilityResult.Success();
    }

    private Task<bool> HasUpcomingReservationsAsync(int roomId, DateOnly today, CancellationToken cancellationToken)
        => _db.Reservations
            .Where(r => r.RoomId == roomId)
            .Where(ReservationRules.IsCurrentOrUpcoming(today))
            .Where(r => ReservationRules.OccupyingStatuses.Contains(r.Status))
            .AnyAsync(cancellationToken);

    /// <summary>Même verrou que la création de réservation : écritures sur la disponibilité sérialisées.</summary>
    private async Task AcquireLockAsync(CancellationToken cancellationToken)
    {
        var result = new SqlParameter("@result", SqlDbType.Int) { Direction = ParameterDirection.Output };
        await _db.Database.ExecuteSqlRawAsync(
            "EXEC @result = sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = @timeout;",
            new object[]
            {
                result,
                new SqlParameter("@resource", SqlDbType.NVarChar, 255) { Value = ReservationRepository.CreationLockResource },
                new SqlParameter("@timeout", SqlDbType.Int) { Value = LockTimeoutMilliseconds }
            },
            cancellationToken);

        // 0 ou 1 : verrou obtenu ; négatif : refusé ou délai dépassé.
        var code = (int)result.Value!;
        if (code < 0)
        {
            throw new InvalidOperationException(
                $"sp_getapplock a renvoyé le code {code} pour le verrou {ReservationRepository.CreationLockResource}.");
        }
    }

    private async Task<bool> IsAdministratorAsync(int staffUserId, CancellationToken cancellationToken)
        => await _db.Users.AsNoTracking().AnyAsync(
            u => u.Id == staffUserId && u.IsActive && u.Role == UserRole.Admin, cancellationToken);
}
