using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Infrastructure.Rooms;

/// <summary>
/// Types de chambre et tarifs, réservés aux Admin actifs (vérifié en base à chaque opération).
/// Modifier un tarif ne change jamais les réservations existantes, dont le tarif reste figé.
/// Journaux : identifiants uniquement.
/// </summary>
public sealed class RoomTypeManagement : IRoomTypeManagement
{
    private const int SqlUniqueIndexViolation = 2601;
    private const int SqlUniqueConstraintViolation = 2627;

    private readonly HotelDbContext _db;
    private readonly ILogger<RoomTypeManagement> _logger;

    public RoomTypeManagement(HotelDbContext db, ILogger<RoomTypeManagement> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<IReadOnlyList<RoomTypeAdminDto>> GetRoomTypesAsync(
        int staffUserId, CancellationToken cancellationToken = default)
    {
        if (!await IsAdministratorAsync(staffUserId, cancellationToken))
        {
            return Array.Empty<RoomTypeAdminDto>();
        }

        return await _db.RoomTypes.AsNoTracking()
            .OrderBy(t => t.PricePerNight)
            .ThenBy(t => t.Name)
            .ThenBy(t => t.Id)
            .Select(t => new RoomTypeAdminDto(
                t.Id,
                t.Name,
                t.Capacity,
                t.PricePerNight,
                t.Description,
                t.Rooms.Count(),
                t.Images.Count()))
            .ToListAsync(cancellationToken);
    }

    public async Task<RoomTypeResult> CreateAsync(
        int staffUserId, RoomTypeRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await IsAdministratorAsync(staffUserId, cancellationToken))
        {
            return RoomTypeResult.Failure(RoomTypeError.NotAuthorized);
        }

        var error = Validate(request);
        if (error is not null)
        {
            return RoomTypeResult.Failure(error.Value);
        }

        var name = RoomTypeRules.NormalizeName(request.Name);
        if (await _db.RoomTypes.AnyAsync(t => t.Name == name, cancellationToken))
        {
            return RoomTypeResult.Failure(RoomTypeError.NameAlreadyUsed);
        }

        var roomType = new RoomType
        {
            Name = name,
            Capacity = request.Capacity,
            PricePerNight = request.PricePerNight,
            Description = TextRules.NormalizeOptional(request.Description)
        };
        _db.RoomTypes.Add(roomType);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            _db.ChangeTracker.Clear();
            return RoomTypeResult.Failure(RoomTypeError.NameAlreadyUsed);
        }

        _logger.LogInformation("Type de chambre {RoomTypeId} créé par le compte {UserId}", roomType.Id, staffUserId);
        return RoomTypeResult.Success(ToDto(roomType, roomCount: 0, imageCount: 0));
    }

    public async Task<RoomTypeResult> UpdateAsync(
        int staffUserId, int roomTypeId, RoomTypeRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await IsAdministratorAsync(staffUserId, cancellationToken))
        {
            return RoomTypeResult.Failure(RoomTypeError.NotAuthorized);
        }

        var roomType = await _db.RoomTypes.FirstOrDefaultAsync(t => t.Id == roomTypeId, cancellationToken);
        if (roomType is null)
        {
            return RoomTypeResult.Failure(RoomTypeError.NotFound);
        }

        var error = Validate(request);
        if (error is not null)
        {
            return RoomTypeResult.Failure(error.Value);
        }

        var name = RoomTypeRules.NormalizeName(request.Name);
        if (await _db.RoomTypes.AnyAsync(t => t.Name == name && t.Id != roomTypeId, cancellationToken))
        {
            return RoomTypeResult.Failure(RoomTypeError.NameAlreadyUsed);
        }

        roomType.Name = name;
        roomType.Capacity = request.Capacity;
        roomType.PricePerNight = request.PricePerNight;
        roomType.Description = TextRules.NormalizeOptional(request.Description);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            _db.ChangeTracker.Clear();
            return RoomTypeResult.Failure(RoomTypeError.NameAlreadyUsed);
        }

        _logger.LogInformation("Type de chambre {RoomTypeId} modifié par le compte {UserId}", roomTypeId, staffUserId);

        var roomCount = await _db.Rooms.CountAsync(r => r.RoomTypeId == roomTypeId, cancellationToken);
        var imageCount = await _db.RoomImages.CountAsync(i => i.RoomTypeId == roomTypeId, cancellationToken);
        return RoomTypeResult.Success(ToDto(roomType, roomCount, imageCount));
    }

    private static RoomTypeError? Validate(RoomTypeRequest request)
    {
        if (!RoomTypeRules.IsValidName(request.Name))
        {
            return RoomTypeError.InvalidName;
        }

        if (!RoomTypeRules.IsValidCapacity(request.Capacity))
        {
            return RoomTypeError.InvalidCapacity;
        }

        if (!RoomTypeRules.IsValidPrice(request.PricePerNight))
        {
            return RoomTypeError.InvalidPrice;
        }

        return RoomTypeRules.IsValidDescription(request.Description) ? null : RoomTypeError.InvalidDescription;
    }

    private static RoomTypeAdminDto ToDto(RoomType roomType, int roomCount, int imageCount)
        => new(roomType.Id, roomType.Name, roomType.Capacity, roomType.PricePerNight,
            roomType.Description, roomCount, imageCount);

    private async Task<bool> IsAdministratorAsync(int staffUserId, CancellationToken cancellationToken)
        => await _db.Users.AsNoTracking().AnyAsync(
            u => u.Id == staffUserId && u.IsActive && u.Role == UserRole.Admin, cancellationToken);

    /// <summary>Doublon de nom détecté par la base (index unique), même si la vérification préalable a été dépassée.</summary>
    private static bool IsUniqueViolation(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sql && sql.Number is SqlUniqueIndexViolation or SqlUniqueConstraintViolation)
            {
                return true;
            }
        }

        return false;
    }
}
