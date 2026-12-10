using HotelBooking.Application.Email;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Infrastructure.Email;

/// <summary>
/// Relit la table OutboxMessages et envoie les e-mails en attente. Chaque message a sa propre portée (DbContext neuf).
/// En cas d'échec, la prochaine tentative est reportée de 1, 2, 4, 8, 16 minutes ; au bout de MaxAttempts, le message
/// passe en Failed et reste en base pour vérification. Les messages survivent à un redémarrage du serveur.
/// </summary>
public sealed class OutboxWorker : BackgroundService
{
    public const int MaxAttempts = 6;
    public const int BatchSize = 20;

    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<OutboxWorker> _logger;

    public OutboxWorker(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        ILogger<OutboxWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessDueMessagesAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Base indisponible, par exemple : on journalise et on réessaie au cycle suivant.
                _logger.LogError(ex, "Erreur du worker d'e-mails (outbox)");
            }

            try
            {
                await Task.Delay(PollInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    /// <summary>Traite les messages dont la prochaine tentative est échue. Public pour les tests.</summary>
    public async Task ProcessDueMessagesAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        List<int> dueIds;
        await using (var scope = _scopeFactory.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HotelDbContext>();
            dueIds = await db.OutboxMessages
                .AsNoTracking()
                .Where(m => m.Status == OutboxStatus.Pending && m.NextAttemptAtUtc <= now)
                .OrderBy(m => m.Id)
                .Select(m => m.Id)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);
        }

        foreach (var id in dueIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ProcessOneAsync(id, cancellationToken);
        }
    }

    private async Task ProcessOneAsync(int messageId, CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<HotelDbContext>();

        var message = await db.OutboxMessages
            .SingleOrDefaultAsync(m => m.Id == messageId && m.Status == OutboxStatus.Pending, cancellationToken);
        if (message is null)
        {
            return;
        }

        var sent = false;
        string? error = null;
        try
        {
            sent = await DispatchAsync(services, message.Kind, message.EntityId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Journalisé avec le type seulement : jamais le message d'exception, qui peut contenir une adresse.
            error = ex.GetType().Name;
        }

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        if (sent)
        {
            message.Status = OutboxStatus.Sent;
            message.SentAtUtc = now;
            message.LastError = null;
        }
        else
        {
            message.Attempts++;
            message.LastError = error ?? "Envoi non effectué";
            if (message.Attempts >= MaxAttempts)
            {
                message.Status = OutboxStatus.Failed;
                _logger.LogError(
                    "E-mail {EmailJobKind} pour l'identifiant {EntityId} abandonné après {Attempts} tentatives",
                    message.Kind, message.EntityId, message.Attempts);
            }
            else
            {
                message.NextAttemptAtUtc = now.AddMinutes(Math.Pow(2, message.Attempts - 1));
                _logger.LogWarning(
                    "E-mail {EmailJobKind} pour l'identifiant {EntityId} : nouvelle tentative prévue, essai {Attempts}/{MaxAttempts}",
                    message.Kind, message.EntityId, message.Attempts, MaxAttempts);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static Task<bool> DispatchAsync(
        IServiceProvider services, EmailJobKind kind, int entityId, CancellationToken cancellationToken)
        => kind switch
        {
            EmailJobKind.ReservationConfirmation => services
                .GetRequiredService<ReservationConfirmationEmailProcessor>()
                .ProcessAsync(entityId, cancellationToken),
            EmailJobKind.SpaRequestConfirmed or EmailJobKind.SpaRequestDeclined => services
                .GetRequiredService<SpaRequestDecisionEmailProcessor>()
                .ProcessAsync(entityId, kind, cancellationToken),
            EmailJobKind.RestaurantBookingConfirmed or EmailJobKind.RestaurantBookingCancelled => services
                .GetRequiredService<RestaurantBookingEmailProcessor>()
                .ProcessAsync(entityId, kind, cancellationToken),
            _ => throw new InvalidOperationException($"Type d'e-mail non pris en charge : {kind}.")
        };
}
