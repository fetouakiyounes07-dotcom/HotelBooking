using FluentAssertions;
using HotelBooking.Application.Restaurant;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Restaurant;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// Gestion des tables : réservée aux comptes Admin actifs (vérifié en base), suppression et désactivation
/// protégées par les réservations, capacité réduite refusée si une réservation à venir est plus grande,
/// réservations à venir filtrées. Chaque test crée sa propre table et son propre compte.
/// </summary>
public class RestaurantTableManagementTests : IClassFixture<SqlServerDatabaseFixture>
{
    private static readonly TimeProvider Clock = new FixedTimeProvider(2026, 12, 10, 12, 0);
    private static readonly DateOnly FutureDate = new(2027, 3, 5);
    private static readonly DateOnly PastDate = new(2026, 11, 1);
    private static readonly TimeOnly Start = new(19, 0);

    private readonly SqlServerDatabaseFixture _fixture;

    public RestaurantTableManagementTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private static string UniqueName() => "Salon-" + Guid.NewGuid().ToString("N")[..8];

    private async Task<int> CreateStaffAsync(UserRole role, bool isActive = true)
    {
        await using var db = _fixture.CreateContext();
        var user = new User
        {
            Email = $"staff-{Guid.NewGuid():N}@example.test",
            PasswordHash = "hash-de-test",
            FirstName = "Camille",
            LastName = "Martin",
            Role = role,
            IsActive = isActive,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    private Task<int> AdminAsync() => CreateStaffAsync(UserRole.Admin);

    private async Task<int> CreateTableAsync(int staffUserId, int capacity = 4)
    {
        await using var db = _fixture.CreateContext();
        var result = await new RestaurantTableManagement(db, Clock)
            .CreateAsync(staffUserId, new RestaurantTableRequest(UniqueName(), capacity));
        result.Succeeded.Should().BeTrue();
        return result.Table!.Id;
    }

    [Fact]
    public async Task Create_trims_the_name_and_starts_active_without_bookings()
    {
        var admin = await AdminAsync();
        var name = UniqueName();
        await using var db = _fixture.CreateContext();

        var result = await new RestaurantTableManagement(db, Clock)
            .CreateAsync(admin, new RestaurantTableRequest("  " + name + "  ", 6));

        result.Succeeded.Should().BeTrue();
        result.Table.Should().BeEquivalentTo(new RestaurantTableDto(result.Table!.Id, name, 6, true, 0));
    }

    [Fact]
    public async Task Create_refuses_a_name_already_used_and_a_capacity_out_of_range()
    {
        var admin = await AdminAsync();
        await using var db = _fixture.CreateContext();
        var service = new RestaurantTableManagement(db, Clock);

        (await service.CreateAsync(admin, new RestaurantTableRequest("T1", 2)))
            .Error.Should().Be(RestaurantTableError.NameAlreadyUsed);
        (await service.CreateAsync(admin, new RestaurantTableRequest(UniqueName(), 0)))
            .Error.Should().Be(RestaurantTableError.InvalidCapacity);
        (await service.CreateAsync(admin, new RestaurantTableRequest(UniqueName(), 13)))
            .Error.Should().Be(RestaurantTableError.InvalidCapacity);
    }

    [Fact]
    public async Task Upcoming_bookings_count_only_confirmed_bookings_from_today_onwards()
    {
        var admin = await AdminAsync();
        var tableId = await CreateTableAsync(admin);
        await _fixture.InsertRestaurantBookingAsync("RB-2027-9101", tableId, FutureDate, Start);
        await _fixture.InsertRestaurantBookingAsync("RB-2027-9102", tableId, FutureDate, new TimeOnly(20, 0),
            RestaurantBookingStatus.Cancelled);
        await _fixture.InsertRestaurantBookingAsync("RB-2026-9103", tableId, PastDate, Start);

        await using var db = _fixture.CreateContext();
        var service = new RestaurantTableManagement(db, Clock);

        var bookings = await service.GetUpcomingBookingsAsync(admin, tableId);
        bookings.Select(b => b.Reference).Should().Equal("RB-2027-9101");

        var table = (await service.GetTablesAsync(admin)).Single(t => t.Id == tableId);
        table.UpcomingBookingCount.Should().Be(1);
    }

    [Fact]
    public async Task Update_refuses_a_capacity_below_an_upcoming_party_and_accepts_one_that_fits()
    {
        var admin = await AdminAsync();
        var tableId = await CreateTableAsync(admin, capacity: 4);
        await _fixture.InsertRestaurantBookingAsync("RB-2027-9201", tableId, FutureDate, Start);
        await using var db = _fixture.CreateContext();
        var service = new RestaurantTableManagement(db, Clock);

        var name = (await service.GetTablesAsync(admin)).Single(t => t.Id == tableId).Name;

        (await service.UpdateAsync(admin, tableId, new RestaurantTableRequest(name, 1)))
            .Error.Should().Be(RestaurantTableError.CapacityBelowUpcomingParty);

        // La réservation compte 2 couverts : une capacité de 2 reste acceptable.
        var accepted = await service.UpdateAsync(admin, tableId, new RestaurantTableRequest(name, 2));
        accepted.Succeeded.Should().BeTrue();
        accepted.Table!.Capacity.Should().Be(2);
    }

    [Fact]
    public async Task Deactivation_is_refused_while_upcoming_bookings_exist_and_reactivation_is_allowed()
    {
        var admin = await AdminAsync();
        var tableId = await CreateTableAsync(admin);
        await _fixture.InsertRestaurantBookingAsync("RB-2027-9301", tableId, FutureDate, Start);
        await using var db = _fixture.CreateContext();
        var service = new RestaurantTableManagement(db, Clock);

        (await service.SetActiveAsync(admin, tableId, false))
            .Error.Should().Be(RestaurantTableError.HasUpcomingBookings);

        // Une table sans réservation à venir se désactive, puis se réactive.
        var emptyTableId = await CreateTableAsync(admin);
        var deactivated = await service.SetActiveAsync(admin, emptyTableId, false);
        deactivated.Succeeded.Should().BeTrue();
        deactivated.Table!.IsActive.Should().BeFalse();

        var reactivated = await service.SetActiveAsync(admin, emptyTableId, true);
        reactivated.Table!.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task Delete_is_refused_for_a_table_that_has_received_bookings_and_works_for_an_unused_one()
    {
        var admin = await AdminAsync();
        var usedTableId = await CreateTableAsync(admin);
        await _fixture.InsertRestaurantBookingAsync("RB-2026-9401", usedTableId, PastDate, Start);
        var unusedTableId = await CreateTableAsync(admin);
        await using var db = _fixture.CreateContext();
        var service = new RestaurantTableManagement(db, Clock);

        (await service.DeleteAsync(admin, usedTableId)).Error.Should().Be(RestaurantTableError.HasBookings);

        var deleted = await service.DeleteAsync(admin, unusedTableId);
        deleted.Succeeded.Should().BeTrue();
        (await service.GetTablesAsync(admin)).Should().NotContain(t => t.Id == unusedTableId);
    }

    [Fact]
    public async Task Employee_and_deactivated_administrator_are_refused_everywhere_and_change_nothing()
    {
        var admin = await AdminAsync();
        var tableId = await CreateTableAsync(admin);
        var employee = await CreateStaffAsync(UserRole.Employee);
        var deactivatedAdmin = await CreateStaffAsync(UserRole.Admin, isActive: false);
        await using var db = _fixture.CreateContext();
        var service = new RestaurantTableManagement(db, Clock);

        foreach (var outsider in new[] { employee, deactivatedAdmin })
        {
            (await service.GetTablesAsync(outsider)).Should().BeEmpty();
            (await service.GetUpcomingBookingsAsync(outsider, tableId)).Should().BeEmpty();
            (await service.CreateAsync(outsider, new RestaurantTableRequest(UniqueName(), 4)))
                .Error.Should().Be(RestaurantTableError.NotAuthorized);
            (await service.UpdateAsync(outsider, tableId, new RestaurantTableRequest("Autre", 3)))
                .Error.Should().Be(RestaurantTableError.NotAuthorized);
            (await service.SetActiveAsync(outsider, tableId, false))
                .Error.Should().Be(RestaurantTableError.NotAuthorized);
            (await service.DeleteAsync(outsider, tableId))
                .Error.Should().Be(RestaurantTableError.NotAuthorized);
        }

        // Rien n'a bougé : la table existe toujours, active, avec son nom d'origine.
        var table = (await service.GetTablesAsync(admin)).Single(t => t.Id == tableId);
        table.IsActive.Should().BeTrue();
        table.Capacity.Should().Be(4);
    }
}
