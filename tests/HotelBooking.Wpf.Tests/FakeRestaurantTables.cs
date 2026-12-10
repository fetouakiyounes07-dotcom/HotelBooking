using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Restaurant;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Wpf.Tests;

/// <summary>Tables en mémoire, avec les mêmes règles de gestion que le service réel.</summary>
public sealed class FakeRestaurantTables : IRestaurantTableManagement
{
    private readonly List<Row> _rows = new();
    private readonly Dictionary<int, List<RestaurantTableBookingDto>> _bookings = new();
    private int _nextId = 1;

    public Exception? ThrowOnLoad { get; set; }

    public int AddTable(string name, int capacity, bool isActive = true)
    {
        var row = new Row { Id = _nextId++, Name = name, Capacity = capacity, IsActive = isActive };
        _rows.Add(row);
        return row.Id;
    }

    public void AddUpcomingBooking(int tableId, string reference, int partySize, DateOnly date, TimeOnly start)
    {
        if (!_bookings.TryGetValue(tableId, out var list))
        {
            list = new List<RestaurantTableBookingDto>();
            _bookings[tableId] = list;
        }

        list.Add(new RestaurantTableBookingDto(list.Count + 1, reference, date, start, partySize, "Alice Durand"));
    }

    public Task<IReadOnlyList<RestaurantTableDto>> GetTablesAsync(int staffUserId, CancellationToken cancellationToken = default)
    {
        if (ThrowOnLoad is not null)
        {
            throw ThrowOnLoad;
        }

        IReadOnlyList<RestaurantTableDto> tables = _rows.OrderBy(r => r.Name).Select(ToDto).ToList();
        return Task.FromResult(tables);
    }

    public Task<IReadOnlyList<RestaurantTableBookingDto>> GetUpcomingBookingsAsync(
        int staffUserId, int tableId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<RestaurantTableBookingDto> bookings = UpcomingBookingsOf(tableId).ToList();
        return Task.FromResult(bookings);
    }

    public Task<RestaurantTableResult> CreateAsync(int staffUserId, RestaurantTableRequest request, CancellationToken cancellationToken = default)
    {
        var error = ValidationError(request);
        var name = RestaurantRules.NormalizeTableName(request.Name);
        if (error is null && _rows.Any(r => r.Name == name))
        {
            error = RestaurantTableError.NameAlreadyUsed;
        }

        if (error is not null)
        {
            return Task.FromResult(RestaurantTableResult.Failure(error.Value));
        }

        var id = AddTable(name, request.Capacity);
        return Task.FromResult(RestaurantTableResult.Success(ToDto(_rows.Single(r => r.Id == id))));
    }

    public Task<RestaurantTableResult> UpdateAsync(int staffUserId, int tableId, RestaurantTableRequest request, CancellationToken cancellationToken = default)
    {
        var row = _rows.SingleOrDefault(r => r.Id == tableId);
        if (row is null)
        {
            return Task.FromResult(RestaurantTableResult.Failure(RestaurantTableError.NotFound));
        }

        var error = ValidationError(request);
        var name = RestaurantRules.NormalizeTableName(request.Name);
        if (error is null && _rows.Any(r => r.Id != tableId && r.Name == name))
        {
            error = RestaurantTableError.NameAlreadyUsed;
        }

        if (error is null && UpcomingBookingsOf(tableId).Any(b => b.PartySize > request.Capacity))
        {
            error = RestaurantTableError.CapacityBelowUpcomingParty;
        }

        if (error is not null)
        {
            return Task.FromResult(RestaurantTableResult.Failure(error.Value));
        }

        row.Name = name;
        row.Capacity = request.Capacity;
        return Task.FromResult(RestaurantTableResult.Success(ToDto(row)));
    }

    public Task<RestaurantTableResult> SetActiveAsync(int staffUserId, int tableId, bool isActive, CancellationToken cancellationToken = default)
    {
        var row = _rows.SingleOrDefault(r => r.Id == tableId);
        if (row is null)
        {
            return Task.FromResult(RestaurantTableResult.Failure(RestaurantTableError.NotFound));
        }

        if (!isActive && UpcomingBookingsOf(tableId).Count > 0)
        {
            return Task.FromResult(RestaurantTableResult.Failure(RestaurantTableError.HasUpcomingBookings));
        }

        row.IsActive = isActive;
        return Task.FromResult(RestaurantTableResult.Success(ToDto(row)));
    }

    public Task<RestaurantTableResult> DeleteAsync(int staffUserId, int tableId, CancellationToken cancellationToken = default)
    {
        var row = _rows.SingleOrDefault(r => r.Id == tableId);
        if (row is null)
        {
            return Task.FromResult(RestaurantTableResult.Failure(RestaurantTableError.NotFound));
        }

        if (UpcomingBookingsOf(tableId).Count > 0)
        {
            return Task.FromResult(RestaurantTableResult.Failure(RestaurantTableError.HasBookings));
        }

        _rows.Remove(row);
        return Task.FromResult(RestaurantTableResult.Success());
    }

    private IReadOnlyList<RestaurantTableBookingDto> UpcomingBookingsOf(int tableId)
        => _bookings.TryGetValue(tableId, out var list) ? list : Array.Empty<RestaurantTableBookingDto>();

    private RestaurantTableDto ToDto(Row row)
        => new(row.Id, row.Name, row.Capacity, row.IsActive, UpcomingBookingsOf(row.Id).Count);

    private static RestaurantTableError? ValidationError(RestaurantTableRequest request)
    {
        if (!RestaurantRules.IsValidTableName(request.Name))
        {
            return RestaurantTableError.InvalidName;
        }

        if (!RestaurantRules.IsValidTableCapacity(request.Capacity))
        {
            return RestaurantTableError.InvalidCapacity;
        }

        return null;
    }

    private sealed class Row
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Capacity { get; set; }
        public bool IsActive { get; set; }
    }
}
