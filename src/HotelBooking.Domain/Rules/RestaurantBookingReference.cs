namespace HotelBooking.Domain.Rules;

/// <summary>
/// Format de la référence de réservation de table : RB-AAAA-NNNN (année de création, numéro d'ordre dans l'année).
/// Même principe que ReservationReference (logique commune dans BookingReferenceFormat).
/// </summary>
public static class RestaurantBookingReference
{
    public const string Code = "RB";

    /// <summary>Longueur d'une référence : "RB-" + 4 + "-" + 4.</summary>
    public const int Length = BookingReferenceFormat.Length;

    public const int MinYear = BookingReferenceFormat.MinYear;
    public const int MaxYear = BookingReferenceFormat.MaxYear;
    public const int MinSequence = BookingReferenceFormat.MinSequence;
    public const int MaxSequence = BookingReferenceFormat.MaxSequence;

    /// <summary>Préfixe commun aux références d'une année : "RB-AAAA-".</summary>
    public static string Prefix(int year) => BookingReferenceFormat.Prefix(Code, year);

    /// <summary>Référence complète, par exemple RB-2027-0042.</summary>
    public static string Format(int year, int sequence) => BookingReferenceFormat.Format(Code, year, sequence);

    /// <summary>Lit une référence au format exact RB-AAAA-NNNN.</summary>
    public static bool TryParse(string? reference, out int year, out int sequence)
        => BookingReferenceFormat.TryParse(Code, reference, out year, out sequence);
}
