using System.Globalization;
using FluentAssertions;
using HotelBooking.Application.Restaurant;
using HotelBooking.Domain.Entities;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// Attribution automatique de la table (décision A) : la plus petite table active assez grande, puis par nom.
/// Base dédiée : les deux salons de 12 couverts ajoutés ici ne doivent pas fausser les autres classes de tests.
/// </summary>
public class RestaurantTableAssignmentTests : IClassFixture<SqlServerDatabaseFixture>
{
    private readonly SqlServerDatabaseFixture _fixture;

    public RestaurantTableAssignmentTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private async Task<CreateRestaurantBookingResult> BookAsync(int partySize)
    {
        await using var db = _fixture.CreateContext();
        var service = SqlServerDatabaseFixture.CreateRestaurantService(db, new FixedTimeProvider(2091));
        return await service.BookAsync(new CreateRestaurantBookingRequest(
            SeedIds.Customer1, new DateOnly(2091, 7, 1), TimeOnly.Parse("19:00", CultureInfo.InvariantCulture), partySize));
    }

    [Fact]
    public async Task Assigns_the_smallest_large_enough_table_then_orders_equal_capacities_by_name_not_by_id()
    {
        // « Z-Salon » est créé avant « A-Salon » : Id plus petit, mais nom plus grand.
        var zSalon = new RestaurantTable { Name = "Z-Salon", Capacity = 12, IsActive = true };
        var aSalon = new RestaurantTable { Name = "A-Salon", Capacity = 12, IsActive = true };
        await using (var db = _fixture.CreateContext())
        {
            db.RestaurantTables.Add(zSalon);
            await db.SaveChangesAsync();
            db.RestaurantTables.Add(aSalon);
            await db.SaveChangesAsync();
        }
        zSalon.Id.Should().BeLessThan(aSalon.Id);

        // La capacité passe avant le nom : T5 (6 couverts) plutôt que A-Salon (12), bien que « A » précède « T ».
        (await BookAsync(5)).Booking!.TableName.Should().Be("T5");

        // À capacité égale, l'ordre du nom l'emporte sur l'ordre des Id.
        (await BookAsync(9)).Booking!.TableName.Should().Be("A-Salon");
        (await BookAsync(9)).Booking!.TableName.Should().Be("Z-Salon");
        (await BookAsync(9)).Error.Should().Be(RestaurantBookingError.NoTableAvailable);
    }
}
