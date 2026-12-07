using HotelBooking.Infrastructure.Email;

namespace HotelBooking.Web.Email;

/// <summary>
/// Lit la file des e-mails de confirmation et les envoie un par un, chacun dans sa propre portée
/// (DbContext neuf). Une erreur sur un e-mail n'arrête jamais la boucle.
/// </summary>
public sealed class ReservationEmailWorker : BackgroundService
{
    private readonly ReservationEmailQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ReservationEmailWorker> _logger;

    public ReservationEmailWorker(
        ReservationEmailQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<ReservationEmailWorker> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var reservationId in _queue.Reader.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await using var scope = _scopeFactory.CreateAsyncScope();
                    var processor = scope.ServiceProvider.GetRequiredService<ReservationConfirmationEmailProcessor>();
                    await processor.ProcessAsync(reservationId, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // Filet de sécurité (base indisponible...). Le processeur ne journalise jamais l'adresse e-mail ;
                    // ici, seule la réservation est identifiée, et l'exception ne vient pas de l'envoi SMTP.
                    _logger.LogError(ex,
                        "Erreur inattendue lors du traitement de l'e-mail de confirmation de la réservation {ReservationId}",
                        reservationId);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Arrêt de l'application.
        }
    }
}
