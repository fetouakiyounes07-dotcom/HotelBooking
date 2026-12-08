using HotelBooking.Application.Spa;

namespace HotelBooking.Application.Abstractions;

/// <summary>
/// Décision du personnel sur une demande de soin en attente (SpaRequestStatusRules) : confirmation ou refus,
/// puis e-mail au client, envoyé en arrière-plan après l'enregistrement.
/// </summary>
public interface ISpaRequestDecisionService
{
    Task<SpaRequestDecisionResult> ConfirmAsync(
        int requestId,
        int staffUserId,
        CancellationToken cancellationToken = default);

    /// <param name="reason">
    /// Motif facultatif (SpaRequestStatusRules.MaxDeclineReasonLength caractères au plus après nettoyage),
    /// enregistré et repris dans l'e-mail, jamais journalisé.
    /// </param>
    Task<SpaRequestDecisionResult> DeclineAsync(
        int requestId,
        int staffUserId,
        string? reason = null,
        CancellationToken cancellationToken = default);
}
