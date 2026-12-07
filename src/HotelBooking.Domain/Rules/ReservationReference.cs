using System.Globalization;

namespace HotelBooking.Domain.Rules;

/// <summary>
/// Format de la référence de réservation : HB-AAAA-NNNN (année de création, numéro d'ordre dans l'année).
/// Largeur fixe : l'ordre alphabétique des références d'une même année suit l'ordre numérique.
/// </summary>
public static class ReservationReference
{
    public const string Code = "HB";

    /// <summary>Longueur d'une référence : "HB-" + 4 + "-" + 4.</summary>
    public const int Length = 12;

    public const int MinYear = 1;
    public const int MaxYear = 9999;
    public const int MinSequence = 1;
    public const int MaxSequence = 9999;

    /// <summary>Préfixe commun aux références d'une année : "HB-AAAA-".</summary>
    public static string Prefix(int year)
    {
        if (year is < MinYear or > MaxYear)
        {
            throw new ArgumentOutOfRangeException(nameof(year), year, $"L'année doit être comprise entre {MinYear} et {MaxYear}.");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{Code}-{year:D4}-");
    }

    /// <summary>Référence complète, par exemple HB-2027-0042.</summary>
    public static string Format(int year, int sequence)
    {
        if (sequence is < MinSequence or > MaxSequence)
        {
            throw new ArgumentOutOfRangeException(nameof(sequence), sequence, $"Le numéro doit être compris entre {MinSequence} et {MaxSequence}.");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{Prefix(year)}{sequence:D4}");
    }

    /// <summary>Lit une référence au format exact HB-AAAA-NNNN.</summary>
    public static bool TryParse(string? reference, out int year, out int sequence)
    {
        year = 0;
        sequence = 0;

        if (reference is null || reference.Length != Length
            || !reference.StartsWith(Code + "-", StringComparison.Ordinal)
            || reference[7] != '-')
        {
            return false;
        }

        var yearPart = reference.AsSpan(3, 4);
        var sequencePart = reference.AsSpan(8, 4);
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
