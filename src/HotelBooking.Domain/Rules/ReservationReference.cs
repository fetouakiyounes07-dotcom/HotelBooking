namespace HotelBooking.Domain.Rules;

/// <summary>
/// Format de la référence de réservation : HB-AAAA-NNNN (année de création, numéro d'ordre dans l'année).
/// Largeur fixe : l'ordre alphabétique des références d'une même année suit l'ordre numérique.
/// La logique de format est commune (BookingReferenceFormat).
/// </summary>
public static class ReservationReference
{
    public const string Code = "HB";

    /// <summary>Longueur d'une référence : "HB-" + 4 + "-" + 4.</summary>
    public const int Length = BookingReferenceFormat.Length;

    public const int MinYear = BookingReferenceFormat.MinYear;
    public const int MaxYear = BookingReferenceFormat.MaxYear;
    public const int MinSequence = BookingReferenceFormat.MinSequence;
    public const int MaxSequence = BookingReferenceFormat.MaxSequence;

    /// <summary>Préfixe commun aux références d'une année : "HB-AAAA-".</summary>
    public static string Prefix(int year) => BookingReferenceFormat.Prefix(Code, year);

    /// <summary>Référence complète, par exemple HB-2027-0042.</summary>
    public static string Format(int year, int sequence) => BookingReferenceFormat.Format(Code, year, sequence);

    /// <summary>Lit une référence au format exact HB-AAAA-NNNN.</summary>
    public static bool TryParse(string? reference, out int year, out int sequence)
        => BookingReferenceFormat.TryParse(Code, reference, out year, out sequence);
}
