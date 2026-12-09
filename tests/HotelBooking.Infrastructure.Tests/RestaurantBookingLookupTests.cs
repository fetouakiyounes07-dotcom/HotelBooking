using System.Globalization;
using FluentAssertions;
using HotelBooking.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>Recherche d'une réservation de table par sa référence RB (RestaurantBookingService.GetByReferenceAsync).</summary>
public class RestaurantBookingLookupTests : IClassFixture<SqlServerDatabaseFixture>
{
    private readonly SqlServerDatabaseFixture _fixture;

    public RestaurantBookingLookupTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task GetByReference_returns_the_booking_with_its_table_name()
    {
        var date = new DateOnly(2095, 7, 1);
        var start = TimeOnly.Parse("19:30", CultureInfo.InvariantCulture);
        var id = await _fixture.InsertRestaurantBookingAsync(
            "RB-2095-0001", SeedIds.TableT3, date, start, customerId: SeedIds.Customer2);

        await using var db = _fixture.CreateContext();
        var service = SqlServerDatabaseFixture.CreateRestaurantService(db, new FixedTimeProvider(2095));

        // Espaces autour de la référence (copier-coller) : acceptés.
        var booking = await service.GetByReferenceAsync("  RB-2095-0001 ");

        booking.Should().NotBeNull();
        booking!.Id.Should().Be(id);
        booking.Reference.Should().Be("RB-2095-0001");
        booking.CustomerId.Should().Be(SeedIds.Customer2);
        booking.TableId.Should().Be(SeedIds.TableT3);
        booking.TableName.Should().Be("T3");
        booking.Date.Should().Be(date);
        booking.StartTime.Should().Be(start);
        booking.Status.Should().Be(RestaurantBookingStatus.Confirmed);
    }

    [Fact]
    public async Task GetByReference_returns_null_for_an_unknown_or_malformed_reference()
    {
        await _fixture.InsertRestaurantBookingAsync(
            "RB-2096-0001", SeedIds.TableT1, new DateOnly(2096, 7, 1), new TimeOnly(19, 0));

        await using var db = _fixture.CreateContext();
        var service = SqlServerDatabaseFixture.CreateRestaurantService(db, new FixedTimeProvider(2096));

        (await service.GetByReferenceAsync("RB-2096-0002")).Should().BeNull();   // bien formée, inconnue
        (await service.GetByReferenceAsync("HB-2096-0001")).Should().BeNull();   // référence de séjour
        (await service.GetByReferenceAsync("RB-2096-1")).Should().BeNull();      // mal formée
        (await service.GetByReferenceAsync(string.Empty)).Should().BeNull();
    }
}
