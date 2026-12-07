using FluentAssertions;
using HotelBooking.Application.Availability;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Availability;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>S'appuie sur le seed : 103 réservée du 10 au 15/01/2027, 302 bloquée du 5 au 20/01/2027.</summary>
public class AvailabilityServiceTests : IClassFixture<SqlServerDatabaseFixture>
{
    private readonly SqlServerDatabaseFixture _fixture;

    public AvailabilityServiceTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private static DateOnly Jan2027(int day) => new(2027, 1, day);

    private async Task<T> WithServiceAsync<T>(Func<AvailabilityService, Task<T>> action)
    {
        await using var db = _fixture.CreateContext();
        return await action(new AvailabilityService(db));
    }

    [Fact]
    public async Task Search_excludes_reserved_and_blocked_rooms_and_sorts_by_price_then_number()
    {
        var page = await WithServiceAsync(s => s.SearchAvailableRoomsAsync(
            new AvailabilitySearchQuery(Jan2027(10), Jan2027(12))));

        page.TotalCount.Should().Be(6);
        page.Items.Select(r => r.Number).Should().Equal("101", "102", "201", "202", "203", "301");
    }

    [Fact]
    public async Task Search_filters_by_capacity_and_room_type()
    {
        var forThree = await WithServiceAsync(s => s.SearchAvailableRoomsAsync(
            new AvailabilitySearchQuery(Jan2027(10), Jan2027(12), Guests: 3)));
        var doubles = await WithServiceAsync(s => s.SearchAvailableRoomsAsync(
            new AvailabilitySearchQuery(Jan2027(10), Jan2027(12), RoomTypeId: SeedIds.RoomTypeDouble)));

        forThree.Items.Select(r => r.Number).Should().Equal("301");
        doubles.Items.Select(r => r.Number).Should().Equal("201", "202", "203");
    }

    [Fact]
    public async Task Search_paginates_on_the_server()
    {
        var page = await WithServiceAsync(s => s.SearchAvailableRoomsAsync(
            new AvailabilitySearchQuery(Jan2027(10), Jan2027(12), Page: 2, PageSize: 4)));

        page.TotalCount.Should().Be(6);
        page.TotalPages.Should().Be(2);
        page.Items.Select(r => r.Number).Should().Equal("203", "301");
    }

    [Fact]
    public async Task Search_returns_an_empty_page_for_a_stay_without_nights()
    {
        var page = await WithServiceAsync(s => s.SearchAvailableRoomsAsync(
            new AvailabilitySearchQuery(Jan2027(12), Jan2027(12))));

        page.TotalCount.Should().Be(0);
        page.Items.Should().BeEmpty();
    }

    [Theory]
    [InlineData(SeedIds.Room103, 12, 14, false)]  // réservations seed
    [InlineData(SeedIds.Room103, 15, 20, true)]   // arrivée le jour du départ
    [InlineData(SeedIds.Room103, 5, 10, true)]    // départ le jour de l'arrivée
    [InlineData(SeedIds.Room302, 19, 21, false)]  // blocage
    [InlineData(SeedIds.Room302, 20, 22, true)]   // fin du blocage (exclue)
    [InlineData(SeedIds.Room101, 10, 12, true)]
    [InlineData(SeedIds.Room101, 12, 10, false)]  // séjour invalide
    [InlineData(99999, 10, 12, false)]            // chambre inconnue
    public async Task IsRoomAvailable_applies_half_open_overlap(int roomId, int checkInDay, int checkOutDay, bool expected)
    {
        var available = await WithServiceAsync(s => s.IsRoomAvailableAsync(roomId, Jan2027(checkInDay), Jan2027(checkOutDay)));

        available.Should().Be(expected);
    }

    [Fact]
    public async Task IsRoomAvailable_can_exclude_the_reservation_being_modified()
    {
        // Seed 1 : 103 [10, 13). Seed 2 : 103 [13, 15).
        var sameDates = await WithServiceAsync(s => s.IsRoomAvailableAsync(SeedIds.Room103, Jan2027(10), Jan2027(13), excludeReservationId: 1));
        var extendedIntoSeed2 = await WithServiceAsync(s => s.IsRoomAvailableAsync(SeedIds.Room103, Jan2027(10), Jan2027(14), excludeReservationId: 1));

        sameDates.Should().BeTrue();
        extendedIntoSeed2.Should().BeFalse();
    }

    [Fact]
    public async Task IsRoomAvailable_ignores_cancelled_reservations_and_refuses_inactive_rooms()
    {
        var march = new DateOnly(2030, 3, 1);
        await _fixture.InsertReservationAsync("HB-1999-0001", SeedIds.Room102, march, march.AddDays(3), ReservationStatus.Cancelled);
        var inactiveRoomId = await _fixture.InsertInactiveRoomAsync("A-INACT");

        (await WithServiceAsync(s => s.IsRoomAvailableAsync(SeedIds.Room102, march, march.AddDays(3)))).Should().BeTrue();
        (await WithServiceAsync(s => s.IsRoomAvailableAsync(inactiveRoomId, march, march.AddDays(3)))).Should().BeFalse();
    }
}
