using FluentAssertions;
using HotelBooking.Application.Email;
using HotelBooking.Infrastructure.Email;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// L'outbox doit être écrite dans la même transaction que la décision métier : sans commit, pas d'e-mail.
/// Chaque test utilise des identifiants d'entité uniques, car la base est partagée par la classe.
/// </summary>
public class OutboxTests : IClassFixture<SqlServerDatabaseFixture>
{
    private static readonly DateTime NowUtc = new(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);

    private readonly SqlServerDatabaseFixture _fixture;

    public OutboxTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Message_is_not_stored_when_the_transaction_is_rolled_back()
    {
        const int entityId = 910_001;
        await using var db = _fixture.CreateContext();
        var writer = new OutboxWriter(db, new FixedTimeProvider(2026, 12, 8));

        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            writer.Add(EmailJob.ReservationConfirmation(entityId));
            await db.SaveChangesAsync();
            await transaction.RollbackAsync();
        }

        await using var check = _fixture.CreateContext();
        (await check.OutboxMessages.CountAsync(m => m.EntityId == entityId)).Should().Be(0);
    }

    [Fact]
    public async Task Message_is_stored_as_pending_and_due_immediately_when_committed()
    {
        const int entityId = 910_002;
        await using var db = _fixture.CreateContext();
        var writer = new OutboxWriter(db, new FixedTimeProvider(2026, 12, 8));

        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            writer.Add(EmailJob.RestaurantBookingCancelled(entityId));
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        }

        await using var check = _fixture.CreateContext();
        var message = await check.OutboxMessages.SingleAsync(m => m.EntityId == entityId);
        message.Kind.Should().Be(EmailJobKind.RestaurantBookingCancelled);
        message.Status.Should().Be(OutboxStatus.Pending);
        message.Attempts.Should().Be(0);
        message.NextAttemptAtUtc.Should().Be(NowUtc);
        message.CreatedAtUtc.Should().Be(NowUtc);
        message.SentAtUtc.Should().BeNull();
        message.LastError.Should().BeNull();
    }
}
