using System.Globalization;

namespace HotelBooking.Domain.Rules;

/// <summary>
/// Format commun des références lisibles CODE-AAAA-NNNN (code de deux lettres, année de création,
/// numéro d'ordre dans l'année). Largeur fixe : l'ordre alphabétique des références d'une même année
/// suit l'ordre numérique. Utilisé par ReservationReference (HB) et RestaurantBookingReference (RB).
/// </summary>
internal static class BookingReferenceFormat
{
    /// <summary>Longueur du code : deux lettres.</summary>
    public const int CodeLength = 2;

    /// <summary>Longueur d'une référence : code + "-" + 4 + "-" + 4.</summary>
    public const int Length = CodeLength + 10;

    public const int MinYear = 1;
    public const int MaxYear = 9999;
    public const int MinSequence = 1;
    public const int MaxSequence = 9999;

    /// <summary>Préfixe commun aux références d'une année : "CODE-AAAA-".</summary>
    public static string Prefix(string code, int year)
    {
        if (year is < MinYear or > MaxYear)
        {
            throw new ArgumentOutOfRangeException(nameof(year), year, $"L'année doit être comprise entre {MinYear} et {MaxYear}.");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{code}-{year:D4}-");
    }

    /// <summary>Référence complète, par exemple HB-2027-0042.</summary>
    public static string Format(string code, int year, int sequence)
    {
        if (sequence is < MinSequence or > MaxSequence)
        {
            throw new ArgumentOutOfRangeException(nameof(sequence), sequence, $"Le numéro doit être compris entre {MinSequence} et {MaxSequence}.");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{Prefix(code, year)}{sequence:D4}");
    }

    /// <summary>Lit une référence au format exact CODE-AAAA-NNNN, pour le code donné.</summary>
    public static bool TryParse(string code, string? reference, out int year, out int sequence)
    {
        year = 0;
        sequence = 0;

        if (reference is null || reference.Length != Length
            || !reference.StartsWith(code + "-", StringComparison.Ordinal)
            || reference[CodeLength + 5] != '-')
        {
            return false;
        }

        var yearPart = reference.AsSpan(CodeLength + 1, 4);
        var sequencePart = reference.AsSpan(CodeLength + 6, 4);
        if (!IsDigits(yearPart) || !IsDigits(sequencePart))
        {
            return false;
        }

        var parsedYear = int.Parse(yearPart, NumberStyles.None, CultureInfo.InvariantCulture);
        var parsedSequence = int.Parse(sequencePart, NumberStyles.None, CultureInfo.InvariantCulture);
        if (parsedYear is < MinYear or > MaxYear || parsedSequence is < MinSequence or > MaxSequence)
        {
            return false;
        }

        year = parsedYear;
        sequence = parsedSequence;
        return true;
    }

    private static bool IsDigits(ReadOnlySpan<char> value)
    {
        foreach (var c in value)
        {
            if (c is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }
}
