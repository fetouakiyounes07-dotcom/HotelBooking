using HotelBooking.Application.Email;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Infrastructure.Email;

/// <summary>
/// Lit la file des e-mails (front-office et back-office) et les envoie un par un, chacun dans sa propre portée (DbContext neuf),
/// avec le processeur correspondant à son type. Une erreur sur un e-mail n'arrête jamais la boucle.
/// </summary>
public sealed class EmailWorker : BackgroundService
{
    private readonly EmailQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<EmailWorker> _logger;

    public EmailWorker(
        EmailQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<EmailWorker> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var job in _queue.Reader.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await using var scope = _scopeFactory.CreateAsyncScope();
                    await ProcessAsync(scope.ServiceProvider, job, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // Filet de sécurité (base indisponible...). Les processeurs ne journalisent jamais l'adresse e-mail ;
                    // ici, seuls le type et l'identifiant sont tracés, et l'exception ne vient pas de l'envoi SMTP.
                    _logger.LogError(ex,
                        "Erreur inattendue lors du traitement de l'e-mail {EmailJobKind} pour l'identifiant {EntityId}",
                        job.Kind, job.EntityId);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Arrêt de l'application.
        }
    }

    private static Task<bool> ProcessAsync(IServiceProvider services, EmailJob job, CancellationToken cancellationToken)
        => job.Kind switch
        {
            EmailJobKind.ReservationConfirmation => services
                .GetRequiredService<ReservationConfirmationEmailProcessor>()
                .ProcessAsync(job.EntityId, cancellationToken),
            EmailJobKind.SpaRequestConfirmed or EmailJobKind.SpaRequestDeclined => services
                .GetRequiredService<SpaRequestDecisionEmailProcessor>()
                .ProcessAsync(job.EntityId, job.Kind, cancellationToken),
            EmailJobKind.RestaurantBookingConfirmed or EmailJobKind.RestaurantBookingCancelled => services
                .GetRequiredService<RestaurantBookingEmailProcessor>()
                .ProcessAsync(job.EntityId, job.Kind, cancellationToken),
            _ => throw new InvalidOperationException($"Type d'e-mail non pris en charge : {job.Kind}.")
        };
}
