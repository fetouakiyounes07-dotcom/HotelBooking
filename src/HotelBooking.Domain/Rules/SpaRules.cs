namespace HotelBooking.Domain.Rules;

/// <summary>Règles du catalogue du spa, écrites une seule fois (reprises par les contraintes CHECK en base).</summary>
public static class SpaRules
{
    /// <summary>Durée minimale d'une prestation, en minutes (incluse).</summary>
    public const int MinDurationMinutes = 15;

    /// <summary>Durée maximale d'une prestation, en minutes (incluse).</summary>
    public const int MaxDurationMinutes = 240;

    /// <summary>Tarif minimal d'une prestation (inclus) : une prestation peut être offerte.</summary>
    public const decimal MinPrice = 0m;

    /// <summary>Longueur maximale d'un nom de catégorie ou de prestation, alignée sur les colonnes.</summary>
    public const int MaxNameLength = 100;

    /// <summary>Longueur maximale d'une description, alignée sur les colonnes.</summary>
    public const int MaxDescriptionLength = 1000;

    /// <summary>Durée acceptée : entre MinDurationMinutes et MaxDurationMinutes, bornes incluses.</summary>
    public static bool IsValidDuration(int durationMinutes)
        => durationMinutes is >= MinDurationMinutes and <= MaxDurationMinutes;

    /// <summary>Tarif accepté : supérieur ou égal à MinPrice.</summary>
    public static bool IsValidPrice(decimal price)
        => price >= MinPrice;
}
