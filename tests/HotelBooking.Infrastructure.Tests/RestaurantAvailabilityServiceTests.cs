using System.Globalization;
using FluentAssertions;
using HotelBooking.Application.Restaurant;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Restaurant;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// Tables libres (RestaurantAvailabilityService). S'appuie sur le seed : tables T1 à T6 (2, 2, 4, 4, 6, 8 couverts).
/// Chaque test utilise sa propre année : horloge au 15 juin à midi, créneaux en juillet.
/// Seules des tables inactives sont ajoutées, pour ne pas fausser l'ordre attendu des autres tests.
/// </summary>
public class RestaurantAvailabilityServiceTests : IClassFixture<SqlServerDatabaseFixture>
{
    private readonly SqlServerDatabaseFixture _fixture;

    public RestaurantAvailabilityServiceTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private static TimeOnly T(string time) => TimeOnly.Parse(time, CultureInfo.InvariantCulture);

    private async Task<RestaurantAvailabilityResult> SearchAsync(
        DateOnly date, string start, int partySize, FixedTimeProvider? clock = null)
    {
        await using var db = _fixture.CreateContext();
        var service = new RestaurantAvailabilityService(db, clock ?? new FixedTimeProvider(date.Year));
        return await service.GetAvailableTablesAsync(new RestaurantAvailabilityQuery(date, T(start), partySize));
    }

    [Fact]
    public async Task Returns_active_tables_large_enough_from_smallest_to_largest_then_by_name()
    {
        var result = await SearchAsync(new DateOnly(2061, 7, 1), "19:00", 3);

        result.Succeeded.Should().BeTrue();
        result.Tables!.Select(t => t.Name).Should().Equal("T3", "T4", "T5", "T6");
    }

    [Fact]
    public async Task Excludes_a_table_booked_on_an_overlapping_slot_but_not_on_a_contiguous_one()
    {
        var date = new DateOnly(2062, 7, 1);
        await _fixture.InsertRestaurantBookingAsync(RestaurantBookingReference.Format(2062, 1), SeedIds.TableT3, date, T("19:00"));

        (await SearchAsync(date, "20:00", 3)).Tables!.Select(t => t.Id).Should().NotContain(SeedIds.TableT3);
        (await SearchAsync(date, "20:30", 3)).Tables!.Select(t => t.Id).Should().Contain(SeedIds.TableT3);
    }

    [Fact]
    public async Task A_cancelled_booking_does_not_occupy_its_table()
    {
        var date = new DateOnly(2063, 7, 1);
        await _fixture.InsertRestaurantBookingAsync(
            RestaurantBookingReference.Format(2063, 1), SeedIds.TableT3, date, T("19:00"), RestaurantBookingStatus.Cancelled);

        (await SearchAsync(date, "19:00", 3)).Tables!.Select(t => t.Id).Should().Contain(SeedIds.TableT3);
    }

    [Fact]
    public async Task Excludes_an_inactive_table()
    {
        await using (var db = _fixture.CreateContext())
        {
            db.RestaurantTables.Add(new RestaurantTable { Name = "Terrasse fermée", Capacity = 2, IsActive = false });
            await db.SaveChangesAsync();
        }

        var result = await SearchAsync(new DateOnly(2064, 7, 1), "19:00", 2);

        result.Tables!.Select(t => t.Name).Should().Equal("T1", "T2", "T3", "T4", "T5", "T6");
    }

    [Theory]
    [InlineData("12:15", 2, 12, RestaurantBookingError.InvalidSlot)]       // hors grille
    [InlineData("19:00", 2, 19, RestaurantBookingError.SlotInPast)]        // créneau qui commence maintenant
    [InlineData("19:00", 0, 12, RestaurantBookingError.InvalidPartySize)]
    public async Task Refuses_an_invalid_or_past_slot_and_an_empty_party(
        string start, int partySize, int clockHour, RestaurantBookingError expected)
    {
        var date = new DateOnly(2065, 7, 1);
        var clock = new FixedTimeProvider(2065, 7, 1, clockHour);

        var result = await SearchAsync(date, start, partySize, clock);

        result.Succeeded.Should().BeFalse();
        result.Error.Should().Be(expected);
    }

    [Fact]
    public async Task Largest_active_table_ignores_inactive_tables()
    {
        await using (var db = _fixture.CreateContext())
        {
            db.RestaurantTables.Add(new RestaurantTable { Name = "Salon fermé", Capacity = 12, IsActive = false });
            await db.SaveChangesAsync();
        }

        await using var context = _fixture.CreateContext();
        var service = new RestaurantAvailabilityService(context, new FixedTimeProvider(2067));

        (await service.GetLargestActiveTableCapacityAsync()).Should().Be(8);
    }

    [Fact]
    public async Task Refuses_a_party_larger_than_every_active_table()
    {
        var result = await SearchAsync(new DateOnly(2066, 7, 1), "19:00", 9);

        result.Error.Should().Be(RestaurantBookingError.NoTableLargeEnough);
    }
}
