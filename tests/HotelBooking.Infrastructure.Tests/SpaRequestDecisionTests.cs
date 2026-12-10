using System.Net.Mail;
using FluentAssertions;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Email;
using HotelBooking.Application.Spa;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Email;
using HotelBooking.Infrastructure.Persistence;
using HotelBooking.Infrastructure.Spa;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// Confirmation et refus d'une demande de soin, puis e-mail au client.
/// S'appuie sur le seed (prestation 1 « Massage Relaxant à l'Huile d'Argan ») ; chaque test crée son client, sa demande
/// et son compte du personnel. La base est partagée par la classe.
/// </summary>
public class SpaRequestDecisionTests : IClassFixture<SqlServerDatabaseFixture>
{
    private const int MassageId = 1;
    private static readonly DateTime DecisionTimeUtc = new(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);

    private readonly SqlServerDatabaseFixture _fixture;

    public SpaRequestDecisionTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private static SpaRequestDecisionService CreateService(HotelDbContext db, IOutboxWriter queue)
        => new(db, queue, new FixedTimeProvider(2026, 12, 8), NullLogger<SpaRequestDecisionService>.Instance);

    private static SpaRequestDecisionEmailProcessor CreateProcessor(HotelDbContext db, IEmailSender sender)
        => new(db, sender,
            Options.Create(new SmtpOptions { Host = "localhost", FromAddress = "test@example.test", RetryDelaySeconds = 0 }),
            NullLogger<SpaRequestDecisionEmailProcessor>.Instance);

    private async Task<int> CreateUserAsync(UserRole role, bool isActive = true)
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

    private async Task<(int RequestId, string Email)> CreateRequestAsync(SpaRequestStatus status = SpaRequestStatus.Pending)
    {
        await using var db = _fixture.CreateContext();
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
            Status = status,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.SpaBookingRequests.Add(request);
        await db.SaveChangesAsync();
        return (request.Id, customer.Email);
    }

    private async Task<SpaBookingRequest> ReloadAsync(int requestId)
    {
        await using var db = _fixture.CreateContext();
        return await db.SpaBookingRequests.AsNoTracking().SingleAsync(r => r.Id == requestId);
    }

    private async Task<SpaRequestDecisionResult> ConfirmAsync(int requestId, int staffId, RecordingEmailQueue queue)
    {
        await using var db = _fixture.CreateContext();
        return await CreateService(db, queue).ConfirmAsync(requestId, staffId);
    }

    private async Task<SpaRequestDecisionResult> DeclineAsync(int requestId, int staffId, string? reason, RecordingEmailQueue queue)
    {
        await using var db = _fixture.CreateContext();
        return await CreateService(db, queue).DeclineAsync(requestId, staffId, reason);
    }

    /// <summary>Traite les e-mails mis en file, comme le ferait le worker du front-office.</summary>
    private async Task<IReadOnlyList<bool>> ProcessQueueAsync(RecordingEmailQueue queue, IEmailSender sender)
    {
        var results = new List<bool>();
        foreach (var job in queue.Jobs)
        {
            await using var db = _fixture.CreateContext();
            results.Add(await CreateProcessor(db, sender).ProcessAsync(job.EntityId, job.Kind));
        }

        return results;
    }

    // ---------- Décision ----------

    [Fact]
    public async Task Confirm_updates_status_and_records_staff_and_decision_date()
    {
        var staffId = await CreateUserAsync(UserRole.Employee);
        var (requestId, _) = await CreateRequestAsync();
        var queue = new RecordingEmailQueue();

        var result = await ConfirmAsync(requestId, staffId, queue);

        result.Succeeded.Should().BeTrue();
        result.Status.Should().Be(SpaRequestStatus.Confirmed);
        var stored = await ReloadAsync(requestId);
        stored.Status.Should().Be(SpaRequestStatus.Confirmed);
        stored.DecidedByUserId.Should().Be(staffId);
        stored.DecidedAtUtc.Should().Be(DecisionTimeUtc);
        stored.DeclineReason.Should().BeNull();
        queue.Jobs.Should().Equal(EmailJob.SpaRequestConfirmed(requestId));
    }

    [Fact]
    public async Task Decline_stores_the_trimmed_reason()
    {
        var staffId = await CreateUserAsync(UserRole.Admin);
        var (requestId, _) = await CreateRequestAsync();
        var queue = new RecordingEmailQueue();

        var result = await DeclineAsync(requestId, staffId, "  Praticienne absente ce jour-là  ", queue);

        result.Succeeded.Should().BeTrue();
        var stored = await ReloadAsync(requestId);
        stored.Status.Should().Be(SpaRequestStatus.Declined);
        stored.DecidedByUserId.Should().Be(staffId);
        stored.DecidedAtUtc.Should().Be(DecisionTimeUtc);
        stored.DeclineReason.Should().Be("Praticienne absente ce jour-là");
        queue.Jobs.Should().Equal(EmailJob.SpaRequestDeclined(requestId));
    }

    [Fact]
    public async Task Decline_rejects_a_reason_over_300_characters_and_changes_nothing()
    {
        var staffId = await CreateUserAsync(UserRole.Employee);
        var (requestId, _) = await CreateRequestAsync();
        var queue = new RecordingEmailQueue();

        var result = await DeclineAsync(requestId, staffId, new string('x', 301), queue);

        result.Error.Should().Be(SpaRequestDecisionError.ReasonTooLong);
        (await ReloadAsync(requestId)).Status.Should().Be(SpaRequestStatus.Pending);
        queue.Jobs.Should().BeEmpty();
    }

    [Theory]
    [InlineData(SpaRequestStatus.Confirmed)]
    [InlineData(SpaRequestStatus.Declined)]
    [InlineData(SpaRequestStatus.Cancelled)]
    public async Task A_request_that_is_no_longer_pending_cannot_be_decided(SpaRequestStatus initial)
    {
        var staffId = await CreateUserAsync(UserRole.Employee);
        // Annulation insérée en base (pas encore de service côté client) ; décisions passées par le service.
        var (requestId, _) = await CreateRequestAsync(
            initial == SpaRequestStatus.Cancelled ? SpaRequestStatus.Cancelled : SpaRequestStatus.Pending);
        if (initial == SpaRequestStatus.Confirmed)
        {
            await ConfirmAsync(requestId, staffId, new RecordingEmailQueue());
        }
        else if (initial == SpaRequestStatus.Declined)
        {
            await DeclineAsync(requestId, staffId, "Complet", new RecordingEmailQueue());
        }

        var before = await ReloadAsync(requestId);
        var queue = new RecordingEmailQueue();

        var confirm = await ConfirmAsync(requestId, staffId, queue);
        var decline = await DeclineAsync(requestId, staffId, "Autre motif", queue);

        confirm.Error.Should().Be(SpaRequestDecisionError.TransitionNotAllowed);
        decline.Error.Should().Be(SpaRequestDecisionError.TransitionNotAllowed);
        var after = await ReloadAsync(requestId);
        after.Status.Should().Be(initial);
        after.DeclineReason.Should().Be(before.DeclineReason);
        after.DecidedAtUtc.Should().Be(before.DecidedAtUtc);
        queue.Jobs.Should().BeEmpty();
    }

    [Theory]
    [InlineData(UserRole.Customer, true)]
    [InlineData(UserRole.Employee, false)]
    public async Task Only_an_active_staff_account_can_decide(UserRole role, bool isActive)
    {
        var userId = await CreateUserAsync(role, isActive);
        var (requestId, _) = await CreateRequestAsync();
        var queue = new RecordingEmailQueue();

        var result = await ConfirmAsync(requestId, userId, queue);

        result.Error.Should().Be(SpaRequestDecisionError.StaffNotAllowed);
        (await ReloadAsync(requestId)).Status.Should().Be(SpaRequestStatus.Pending);
        queue.Jobs.Should().BeEmpty();
    }

    [Fact]
    public async Task Unknown_request_is_reported()
    {
        var staffId = await CreateUserAsync(UserRole.Employee);
        var queue = new RecordingEmailQueue();

        var result = await ConfirmAsync(int.MaxValue, staffId, queue);

        result.Error.Should().Be(SpaRequestDecisionError.RequestNotFound);
        queue.Jobs.Should().BeEmpty();
    }

    // ---------- E-mail ----------

    [Fact]
    public async Task Email_is_sent_after_confirmation()
    {
        var staffId = await CreateUserAsync(UserRole.Employee);
        var (requestId, email) = await CreateRequestAsync();
        var queue = new RecordingEmailQueue();
        var sender = new RecordingEmailSender();

        await ConfirmAsync(requestId, staffId, queue);
        var results = await ProcessQueueAsync(queue, sender);

        results.Should().Equal(true);
        var message = sender.Sent.Should().ContainSingle().Subject;
        message.To.Should().Be(email);
        message.Subject.Should().Be("Votre demande de soin est confirmée");
        message.Body.Should().Contain("Bonjour Alice Durand,")
            .And.Contain("Soin : Massage Relaxant à l'Huile d'Argan")
            .And.Contain("Date : 15 décembre 2026")
            .And.Contain("Heure : 14:30")
            .And.NotContain("Motif")
            .And.NotContain("Pression douce");
    }

    [Fact]
    public async Task Email_is_sent_after_decline_with_the_reason()
    {
        var staffId = await CreateUserAsync(UserRole.Employee);
        var (requestId, email) = await CreateRequestAsync();
        var queue = new RecordingEmailQueue();
        var sender = new RecordingEmailSender();

        await DeclineAsync(requestId, staffId, "Praticienne absente ce jour-là", queue);
        var results = await ProcessQueueAsync(queue, sender);

        results.Should().Equal(true);
        var message = sender.Sent.Should().ContainSingle().Subject;
        message.To.Should().Be(email);
        message.Subject.Should().Be("Votre demande de soin n'a pas pu être acceptée");
        message.Body.Should().Contain("Soin : Massage Relaxant à l'Huile d'Argan")
            .And.Contain("Date : 15 décembre 2026")
            .And.Contain("Heure : 14:30")
            .And.Contain("Motif : Praticienne absente ce jour-là");
    }

    [Fact]
    public async Task Email_after_decline_without_reason_has_no_reason_line()
    {
        var staffId = await CreateUserAsync(UserRole.Employee);
        var (requestId, _) = await CreateRequestAsync();
        var queue = new RecordingEmailQueue();
        var sender = new RecordingEmailSender();

        await DeclineAsync(requestId, staffId, "   ", queue);
        await ProcessQueueAsync(queue, sender);

        (await ReloadAsync(requestId)).DeclineReason.Should().BeNull();
        var message = sender.Sent.Should().ContainSingle().Subject;
        message.Subject.Should().Be("Votre demande de soin n'a pas pu être acceptée");
        message.Body.Should().NotContain("Motif");
    }

    [Theory]
    [InlineData(EmailJobKind.SpaRequestConfirmed)]
    [InlineData(EmailJobKind.SpaRequestDeclined)]
    public async Task No_send_attempt_for_a_cancelled_request(EmailJobKind kind)
    {
        var (requestId, _) = await CreateRequestAsync(SpaRequestStatus.Cancelled);
        var sender = new RecordingEmailSender();

        await using var db = _fixture.CreateContext();
        var sent = await CreateProcessor(db, sender).ProcessAsync(requestId, kind);

        sent.Should().BeFalse();
        sender.Attempts.Should().BeEmpty();
    }

    [Fact]
    public async Task No_send_attempt_when_the_status_no_longer_matches_the_email()
    {
        var staffId = await CreateUserAsync(UserRole.Employee);
        var (requestId, _) = await CreateRequestAsync();
        await DeclineAsync(requestId, staffId, null, new RecordingEmailQueue());
        var sender = new RecordingEmailSender();

        await using var db = _fixture.CreateContext();
        var sent = await CreateProcessor(db, sender).ProcessAsync(requestId, EmailJobKind.SpaRequestConfirmed);

        sent.Should().BeFalse();
        sender.Attempts.Should().BeEmpty();
    }

    [Fact]
    public async Task Smtp_failure_is_retried_then_reported_without_throwing()
    {
        var staffId = await CreateUserAsync(UserRole.Employee);
        var (requestId, email) = await CreateRequestAsync();
        var queue = new RecordingEmailQueue();
        var sender = new RecordingEmailSender { FailFor = email };

        await ConfirmAsync(requestId, staffId, queue);
        var results = await ProcessQueueAsync(queue, sender);

        results.Should().Equal(false);
        sender.Attempts.Should().HaveCount(ReservationConfirmationEmailProcessor.MaxAttempts);
        // La décision reste enregistrée même si l'e-mail n'est pas parti.
        (await ReloadAsync(requestId)).Status.Should().Be(SpaRequestStatus.Confirmed);
    }

    [Fact]
    public async Task Database_rejects_decision_fields_on_a_pending_request()
    {
        var staffId = await CreateUserAsync(UserRole.Employee);
        var (requestId, _) = await CreateRequestAsync();

        await using var db = _fixture.CreateContext();
        var act = () => db.SpaBookingRequests.Where(r => r.Id == requestId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.DecidedByUserId, staffId)
                .SetProperty(r => r.DecidedAtUtc, DecisionTimeUtc));

        await act.Should().ThrowAsync<Microsoft.Data.SqlClient.SqlException>()
            .Where(e => e.Message.Contains("CK_SpaBookingRequests_Decision"));
    }

    /// <summary>File en mémoire : garde les e-mails demandés, dans l'ordre.</summary>
    private sealed class RecordingEmailQueue : IOutboxWriter
    {
        public List<EmailJob> Jobs { get; } = new();

        public void Add(EmailJob job)
        {
            Jobs.Add(job);
        }
    }

    /// <summary>Faux expéditeur : enregistre les tentatives et simule des erreurs SMTP.</summary>
    private sealed class RecordingEmailSender : IEmailSender
    {
        public List<string> Attempts { get; } = new();
        public List<EmailMessage> Sent { get; } = new();

        /// <summary>Destinataire pour lequel chaque envoi échoue.</summary>
        public string? FailFor { get; init; }

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            Attempts.Add(message.To);

            if (message.To == FailFor)
            {
                throw new SmtpException(SmtpStatusCode.ServiceNotAvailable, "Serveur SMTP indisponible (simulé).");
            }

            Sent.Add(message);
            return Task.CompletedTask;
        }
    }
}
