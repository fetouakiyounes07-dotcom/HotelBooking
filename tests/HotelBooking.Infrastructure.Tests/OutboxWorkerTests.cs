using System.Net.Mail;
using FluentAssertions;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Email;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Email;
using HotelBooking.Infrastructure.Persistence;
using HotelBooking.Infrastructure.Spa;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// Worker de l'outbox : envoi réussi, backoff exponentiel, passage à Failed.
/// Faux expéditeur (aucun e-mail réel) et horloge contrôlée. Chaque test crée ses propres demandes.
/// Le worker traite toute la table : les assertions ne portent donc que sur les lignes du test.
/// </summary>
public class OutboxWorkerTests : IClassFixture<SqlServerDatabaseFixture>
{
    private const int MassageId = 1;

    private readonly SqlServerDatabaseFixture _fixture;

    public OutboxWorkerTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Successful_send_marks_the_message_as_sent_and_is_not_repeated()
    {
        var (requestId, email) = await QueueDecisionAsync(confirm: true);
        var sender = new FakeEmailSender();
        var services = BuildServices(sender);

        await RunWorkerAsync(services, minute: 0);
        await RunWorkerAsync(services, minute: 30);

        var message = await ReloadMessageAsync(requestId);
        message.Status.Should().Be(OutboxStatus.Sent);
        message.SentAtUtc.Should().Be(At(0));
        message.LastError.Should().BeNull();
        sender.Sent.Count(m => m.To == email).Should().Be(1, "un message envoyé ne doit pas partir deux fois");
    }

    [Fact]
    public async Task Failed_sends_back_off_exponentially_then_stop_at_failed()
    {
        var (requestId, email) = await QueueDecisionAsync(confirm: true);
        var sender = new FakeEmailSender { Fail = true };
        var services = BuildServices(sender);

        // Première tentative à 12:00 : échec, prochaine tentative à 12:01.
        await RunWorkerAsync(services, minute: 0);
        var message = await ReloadMessageAsync(requestId);
        message.Status.Should().Be(OutboxStatus.Pending);
        message.Attempts.Should().Be(1);
        message.NextAttemptAtUtc.Should().Be(At(1));
        message.LastError.Should().Be("Envoi non effectué");

        // Pas encore échu : le worker n'y touche pas.
        await RunWorkerAsync(services, minute: 0);
        (await ReloadMessageAsync(requestId)).Attempts.Should().Be(1);

        // Délais : 1, 2, 4, 8, 16 minutes. Les tentatives suivent ces échéances exactes.
        var schedule = new[] { (Run: 1, Next: 3), (Run: 3, Next: 7), (Run: 7, Next: 15), (Run: 15, Next: 31) };
        var attempt = 2;
        foreach (var step in schedule)
        {
            await RunWorkerAsync(services, minute: step.Run);
            message = await ReloadMessageAsync(requestId);
            message.Status.Should().Be(OutboxStatus.Pending);
            message.Attempts.Should().Be(attempt);
            message.NextAttemptAtUtc.Should().Be(At(step.Next));
            attempt++;
        }

        // Sixième et dernière tentative à 12:31 : passage à Failed, plus aucune échéance.
        await RunWorkerAsync(services, minute: 31);
        message = await ReloadMessageAsync(requestId);
        message.Status.Should().Be(OutboxStatus.Failed);
        message.Attempts.Should().Be(OutboxWorker.MaxAttempts);
        message.SentAtUtc.Should().BeNull();

        // Un message Failed n'est plus repris, même bien après son échéance.
        var attemptsBefore = sender.Attempts.Count(a => a == email);
        await RunWorkerAsync(services, minute: 59);
        sender.Attempts.Count(a => a == email).Should().Be(attemptsBefore);
        (await ReloadMessageAsync(requestId)).Status.Should().Be(OutboxStatus.Failed);
    }

    [Fact]
    public async Task Message_that_succeeds_after_a_failure_is_marked_sent_without_error()
    {
        var (requestId, email) = await QueueDecisionAsync(confirm: false);
        var sender = new FakeEmailSender { Fail = true };
        var services = BuildServices(sender);

        await RunWorkerAsync(services, minute: 0);
        (await ReloadMessageAsync(requestId)).Attempts.Should().Be(1);

        sender.Fail = false;
        await RunWorkerAsync(services, minute: 1);

        var message = await ReloadMessageAsync(requestId);
        message.Status.Should().Be(OutboxStatus.Sent);
        message.SentAtUtc.Should().Be(At(1));
        message.LastError.Should().BeNull();
        sender.Sent.Count(m => m.To == email).Should().Be(1);
    }

    // ---------- Aides ----------

    private static DateTime At(int minute) => new(2026, 12, 8, 12, minute, 0, DateTimeKind.Utc);

    private IServiceProvider BuildServices(FakeEmailSender sender)
    {
        // Un contexte neuf par portée, comme en production.
        return new ServiceCollection()
            .AddScoped<IEmailSender>(_ => sender)
            .AddSingleton<IOptions<SmtpOptions>>(Options.Create(new SmtpOptions
            {
                Host = "localhost",
                FromAddress = "test@example.test",
                RetryDelaySeconds = 0
            }))
            .AddSingleton<ILogger<SpaRequestDecisionEmailProcessor>>(NullLogger<SpaRequestDecisionEmailProcessor>.Instance)
            .AddScoped<SpaRequestDecisionEmailProcessor>()
            .AddScoped(_ => _fixture.CreateContext())
            .BuildServiceProvider();
    }

    private static async Task RunWorkerAsync(IServiceProvider services, int minute)
    {
        var worker = new OutboxWorker(
            services.GetRequiredService<IServiceScopeFactory>(),
            new FixedTimeProvider(2026, 12, 8, 12, minute),
            NullLogger<OutboxWorker>.Instance);
        await worker.ProcessDueMessagesAsync(CancellationToken.None);
    }

    private async Task<(int RequestId, string Email)> QueueDecisionAsync(bool confirm)
    {
        var clock = new FixedTimeProvider(2026, 12, 8, 12, 0);
        await using var db = _fixture.CreateContext();

        var staff = new User
        {
            Email = $"staff-{Guid.NewGuid():N}@example.test",
            PasswordHash = "hash-de-test",
            FirstName = "Camille",
            LastName = "Martin",
            Role = UserRole.Employee,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        var customer = new Customer
        {
            FirstName = "Alice",
            LastName = "Durand",
            Email = $"spa-{Guid.NewGuid():N}@example.test",
            Phone = "0600000000",
            CreatedAtUtc = DateTime.UtcNow
        };
        var request = new SpaBookingRequest
        {
            Customer = customer,
            SpaServiceId = MassageId,
            RequestedDate = new DateOnly(2026, 12, 15),
            RequestedTime = new TimeOnly(14, 30),
            Notes = "Pression douce",
            Status = SpaRequestStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Users.Add(staff);
        db.SpaBookingRequests.Add(request);
        await db.SaveChangesAsync();

        // La décision et son message d'outbox sont écrits par le même contexte, dans la même transaction.
        var service = new SpaRequestDecisionService(db, new OutboxWriter(db, clock), clock,
            NullLogger<SpaRequestDecisionService>.Instance);
        if (confirm)
        {
            await service.ConfirmAsync(request.Id, staff.Id);
        }
        else
        {
            await service.DeclineAsync(request.Id, staff.Id, "Complet");
        }

        return (request.Id, customer.Email);
    }

    private async Task<OutboxMessage> ReloadMessageAsync(int entityId)
    {
        await using var db = _fixture.CreateContext();
        return await db.OutboxMessages.AsNoTracking().SingleAsync(m => m.EntityId == entityId);
    }

    /// <summary>Faux expéditeur : enregistre les tentatives, lève une erreur SMTP tant que Fail est vrai.</summary>
    private sealed class FakeEmailSender : IEmailSender
    {
        public List<string> Attempts { get; } = new();
        public List<EmailMessage> Sent { get; } = new();
        public bool Fail { get; set; }

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            Attempts.Add(message.To);
            if (Fail)
            {
                throw new SmtpException(SmtpStatusCode.ServiceNotAvailable, "Serveur SMTP indisponible (simulé).");
            }

            Sent.Add(message);
            return Task.CompletedTask;
        }
    }
}
