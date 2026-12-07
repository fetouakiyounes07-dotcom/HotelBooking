using FluentAssertions;
using HotelBooking.Application.Reservations;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Reservations;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace HotelBooking.Infrastructure.Tests;

public class SqlReferenceGeneratorTests : IClassFixture<SqlServerDatabaseFixture>
{
    private readonly SqlServerDatabaseFixture _fixture;

    public SqlReferenceGeneratorTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private async Task<string> NextInTransactionAsync(int year)
    {
        await using var db = _fixture.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        return await new SqlReferenceGenerator(db).NextAsync(year);
    }

    private async Task<string> CreateReferenceAsync(int creationYear, int roomId, DateOnly checkIn)
    {
        await using var db = _fixture.CreateContext();
        var result = await SqlServerDatabaseFixture.CreateRepository(db, new FixedTimeProvider(creationYear))
            .CreateAsync(new CreateReservationRequest(SeedIds.Customer2, roomId, checkIn, checkIn.AddDays(1), 1, 0));
        result.Succeeded.Should().BeTrue();
        return result.Reservation!.Reference;
    }

    [Fact]
    public async Task NextAsync_requires_an_open_transaction()
    {
        await using var db = _fixture.CreateContext();

        var act = () => new SqlReferenceGenerator(db).NextAsync(2030);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task NextAsync_continues_after_the_seeded_references()
        => (await NextInTransactionAsync(2026)).Should().Be("HB-2026-0004");

    [Fact]
    public async Task NextAsync_starts_at_one_for_a_year_without_reservations()
        => (await NextInTransactionAsync(2035)).Should().Be("HB-2035-0001");

    [Fact]
    public async Task NextAsync_follows_the_highest_reference_of_the_year()
    {
        await _fixture.InsertReservationAsync("HB-2038-0041", SeedIds.Room101, new DateOnly(2038, 1, 1), new DateOnly(2038, 1, 2), ReservationStatus.CheckedOut);
        await _fixture.InsertReservationAsync("HB-2039-0900", SeedIds.Room101, new DateOnly(2039, 1, 1), new DateOnly(2039, 1, 2), ReservationStatus.CheckedOut);

        (await NextInTransactionAsync(2038)).Should().Be("HB-2038-0042");
    }

    [Fact]
    public async Task Created_reservations_are_numbered_per_year_of_creation()
    {
        var stay = new DateOnly(2036, 8, 1);

        var first = await CreateReferenceAsync(2036, SeedIds.Room201, stay);
        var second = await CreateReferenceAsync(2036, SeedIds.Room202, stay);
        var nextYear = await CreateReferenceAsync(2037, SeedIds.Room203, stay);

        first.Should().Be("HB-2036-0001");
        second.Should().Be("HB-2036-0002");
        nextYear.Should().Be("HB-2037-0001");
    }
}
