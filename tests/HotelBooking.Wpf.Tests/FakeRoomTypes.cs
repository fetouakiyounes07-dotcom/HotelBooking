using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Wpf.Tests;

/// <summary>
/// Types de chambre en mémoire, avec les mêmes règles de nom, de capacité, de tarif et de description que le
/// service réel. Calls compte les appels reçus : un écran réservé aux Admin ne doit en faire aucun.
/// </summary>
public sealed class FakeRoomTypes : IRoomTypeManagement
{
    private readonly List<RoomTypeAdminDto> _rows = new();
    private int _nextId = 1;

    public int Calls { get; private set; }
    public Exception? ThrowOnLoad { get; set; }
    public Exception? ThrowOnSave { get; set; }

    public RoomTypeAdminDto Add(string name, int capacity, decimal price, string? description = null, int rooms = 0, int images = 0)
    {
        var dto = new RoomTypeAdminDto(_nextId++, name, capacity, price, description, rooms, images);
        _rows.Add(dto);
        return dto;
    }

    public Task<IReadOnlyList<RoomTypeAdminDto>> GetRoomTypesAsync(int staffUserId, CancellationToken cancellationToken = default)
    {
        Calls++;
        if (ThrowOnLoad is not null)
        {
            throw ThrowOnLoad;
        }

        IReadOnlyList<RoomTypeAdminDto> list = _rows.OrderBy(t => t.PricePerNight).ThenBy(t => t.Name).ToList();
        return Task.FromResult(list);
    }

    public Task<RoomTypeResult> CreateAsync(int staffUserId, RoomTypeRequest request, CancellationToken cancellationToken = default)
    {
        Calls++;
        if (ThrowOnSave is not null)
        {
            throw ThrowOnSave;
        }

        var error = Validate(request);
        var name = RoomTypeRules.NormalizeName(request.Name);
        if (error is null && _rows.Any(t => t.Name == name))
        {
            error = RoomTypeError.NameAlreadyUsed;
        }

        if (error is not null)
        {
            return Task.FromResult(RoomTypeResult.Failure(error.Value));
        }

        var dto = Add(name, request.Capacity, request.PricePerNight, TextRules.NormalizeOptional(request.Description));
        return Task.FromResult(RoomTypeResult.Success(dto));
    }

    public Task<RoomTypeResult> UpdateAsync(int staffUserId, int roomTypeId, RoomTypeRequest request, CancellationToken cancellationToken = default)
    {
        Calls++;
        if (ThrowOnSave is not null)
        {
            throw ThrowOnSave;
        }

        var index = _rows.FindIndex(t => t.Id == roomTypeId);
        if (index < 0)
        {
            return Task.FromResult(RoomTypeResult.Failure(RoomTypeError.NotFound));
        }

        var error = Validate(request);
        var name = RoomTypeRules.NormalizeName(request.Name);
        if (error is null && _rows.Any(t => t.Id != roomTypeId && t.Name == name))
        {
            error = RoomTypeError.NameAlreadyUsed;
        }

        if (error is not null)
        {
            return Task.FromResult(RoomTypeResult.Failure(error.Value));
        }

        var old = _rows[index];
        var updated = new RoomTypeAdminDto(
            old.Id, name, request.Capacity, request.PricePerNight,
            TextRules.NormalizeOptional(request.Description), old.RoomCount, old.ImageCount);
        _rows[index] = updated;
        return Task.FromResult(RoomTypeResult.Success(updated));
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
}
