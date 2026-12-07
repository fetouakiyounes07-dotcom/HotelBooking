using FluentAssertions;
using HotelBooking.Application.Rooms;
using HotelBooking.Infrastructure.Rooms;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>S'appuie sur le seed : types Simple (1 pers., 75 €), Double (2 pers., 110 €), Suite (4 pers., 220 €).</summary>
public class RoomCatalogTests : IClassFixture<SqlServerDatabaseFixture>
{
    private readonly SqlServerDatabaseFixture _fixture;

    public RoomCatalogTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private async Task<T> WithCatalogAsync<T>(Func<RoomCatalog, Task<T>> action)
    {
        await using var db = _fixture.CreateContext();
        return await action(new RoomCatalog(db));
    }

    [Fact]
    public async Task GetRoomTypes_returns_all_types_sorted_by_price()
    {
        var types = await WithCatalogAsync(c => c.GetRoomTypesAsync());

        types.Should().Equal(
            new RoomTypeDto(SeedIds.RoomTypeSimple, "Simple", 1, 75.00m),
            new RoomTypeDto(SeedIds.RoomTypeDouble, "Double", 2, 110.00m),
            new RoomTypeDto(SeedIds.RoomTypeSuite, "Suite", 4, 220.00m));
    }

    [Fact]
    public async Task GetRoomSummary_returns_room_with_its_type()
    {
        var room = await WithCatalogAsync(c => c.GetRoomSummaryAsync(SeedIds.Room201));

        room.Should().Be(new RoomSummaryDto(
            SeedIds.Room201, "201", 2, SeedIds.RoomTypeDouble, "Double",
            "Chambre double avec grand lit.", 2, 110.00m, IsActive: true));
    }

    [Fact]
    public async Task GetRoomSummary_returns_inactive_room_flagged_as_such()
    {
        var roomId = await _fixture.InsertInactiveRoomAsync("C-INACT");

        var room = await WithCatalogAsync(c => c.GetRoomSummaryAsync(roomId));

        room.Should().NotBeNull();
        room!.Number.Should().Be("C-INACT");
        room.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task GetRoomSummary_returns_null_for_unknown_room()
    {
        var room = await WithCatalogAsync(c => c.GetRoomSummaryAsync(99999));

        room.Should().BeNull();
    }
}
