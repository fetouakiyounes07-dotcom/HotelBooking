namespace HotelBooking.Domain.Rules;

/// <summary>Règles des fiches clients (et des noms de personnes), écrites une seule fois.</summary>
public static class CustomerRules
{
    /// <summary>Longueur maximale d'un prénom ou d'un nom, alignée sur les colonnes Users et Customers.</summary>
    public const int MaxNameLength = 100;

    /// <summary>Longueur minimale d'un numéro de téléphone normalisé.</summary>
    public const int MinPhoneLength = 6;

    /// <summary>Longueur maximale d'un numéro de téléphone, alignée sur la colonne Customers.Phone.</summary>
    public const int MaxPhoneLength = 30;

    /// <summary>Nombre minimal de chiffres dans un numéro de téléphone.</summary>
    public const int MinPhoneDigits = 6;

    private const string PhoneSeparators = " -.()";

    /// <summary>Nom normalisé : espaces de début et de fin retirés. Chaîne vide si null.</summary>
    public static string NormalizeName(string? name)
        => (name ?? string.Empty).Trim();

    /// <summary>Prénom ou nom accepté : non vide après normalisation et au plus MaxNameLength caractères.</summary>
    public static bool IsValidName(string? name)
    {
        var normalized = NormalizeName(name);
        return normalized.Length > 0 && normalized.Length <= MaxNameLength;
    }

    /// <summary>Téléphone normalisé : espaces de début et de fin retirés. Chaîne vide si null.</summary>
    public static string NormalizePhone(string? phone)
        => (phone ?? string.Empty).Trim();

    /// <summary>
    /// Contrôle de forme d'un téléphone normalisé : entre MinPhoneLength et MaxPhoneLength caractères,
    /// uniquement des chiffres, des espaces et « - . ( ) », un « + » facultatif en première position,
    /// et au moins MinPhoneDigits chiffres.
    /// </summary>
    public static bool IsValidPhone(string normalizedPhone)
    {
        if (string.IsNullOrEmpty(normalizedPhone)
            || normalizedPhone.Length < MinPhoneLength
            || normalizedPhone.Length > MaxPhoneLength)
        {
            return false;
        }

        var digits = 0;
        for (var i = 0; i < normalizedPhone.Length; i++)
        {
            var c = normalizedPhone[i];
            if (char.IsAsciiDigit(c))
            {
                digits++;
            }
            else if (c == '+' ? i != 0 : !PhoneSeparators.Contains(c))
            {
                return false;
            }
        }

        return digits >= MinPhoneDigits;
    }
}
