using HotelBooking.Domain.Enums;

namespace HotelBooking.Domain.Rules;

/// <summary>
/// Cycle de vie d'une demande de soin, écrit une seule fois (repris par la contrainte CHECK en base).
/// Seules transitions autorisées : Pending → Confirmed ou Declined (personnel), Pending → Cancelled (client).
/// Toute autre transition est refusée, y compris un statut identique.
/// </summary>
public static class SpaRequestStatusRules
{
    /// <summary>Longueur maximale du motif de refus, alignée sur la colonne.</summary>
    public const int MaxDeclineReasonLength = 300;

    public static bool CanTransition(SpaRequestStatus from, SpaRequestStatus to, SpaRequestActor actor)
        => (from, to, actor) switch
        {
            (SpaRequestStatus.Pending, SpaRequestStatus.Confirmed, SpaRequestActor.Staff) => true,
            (SpaRequestStatus.Pending, SpaRequestStatus.Declined, SpaRequestActor.Staff) => true,
            (SpaRequestStatus.Pending, SpaRequestStatus.Cancelled, SpaRequestActor.Customer) => true,
            _ => false
        };

    /// <summary>Statut qui résulte d'une décision du personnel (date et auteur de la décision renseignés).</summary>
    public static bool IsStaffDecision(SpaRequestStatus status)
        => status is SpaRequestStatus.Confirmed or SpaRequestStatus.Declined;

    /// <summary>Motif facultatif : absent, ou au plus MaxDeclineReasonLength caractères.</summary>
    public static bool IsValidDeclineReason(string? reason)
        => reason is null || reason.Length <= MaxDeclineReasonLength;

    /// <summary>Motif nettoyé : espaces de début et de fin retirés, null si vide.</summary>
    public static string? NormalizeDeclineReason(string? reason)
        => string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
}
