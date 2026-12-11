namespace HotelBooking.Domain.Rules;

/// <summary>Règles d'un blocage de chambre (travaux, indisponibilité). Intervalle demi-ouvert [début, fin).</summary>
public static class RoomBlockRules
{
    public const int MaxReasonLength = 500;

    /// <summary>Au moins une nuit : la fin doit être après le début.</summary>
    public static bool IsValidPeriod(DateOnly start, DateOnly end) => end > start;

    /// <summary>Motif obligatoire, de 1 à MaxReasonLength caractères une fois les espaces retirés.</summary>
    public static bool IsValidReason(string? reason)
        => reason is not null && reason.Trim().Length is >= 1 and <= MaxReasonLength;

    public static string NormalizeReason(string reason) => reason.Trim();

    /// <summary>Un blocage déjà terminé fait partie de l'historique : il ne se supprime plus.</summary>
    public static bool CanRemove(DateOnly end, DateOnly today) => end > today;
}
