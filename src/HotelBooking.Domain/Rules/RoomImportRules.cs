using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace HotelBooking.Domain.Rules;

/// <summary>
/// Règles d'import des chambres (CSV ou Excel) : chaque ligne est validée avant toute écriture.
/// Les champs texte qui commencent par un caractère de formule sont refusés, pour qu'un tableur ne les exécute pas.
/// </summary>
public static class RoomImportRules
{
    public const int MaxRows = 500;
    public const int MaxFileBytes = 2 * 1024 * 1024;
    public const int MaxNumberLength = 10;
    public const int MinFloor = 0;
    public const int MaxFloor = 50;

    // En-têtes normalisés (minuscules, sans accents) : voir NormalizeHeader.
    public const string HeaderNumber = "numero";
    public const string HeaderFloor = "etage";
    public const string HeaderRoomType = "type de chambre";
    public const string HeaderActive = "actif";

    private static readonly Regex NumberPattern = new("^[A-Za-z0-9][A-Za-z0-9-]*$", RegexOptions.CultureInvariant);
    private static readonly string[] FormulaStarts = { "=", "+", "-", "@", "\t", "\r" };
    private static readonly string[] TrueWords = { string.Empty, "oui", "o", "1", "vrai", "true", "yes" };
    private static readonly string[] FalseWords = { "non", "n", "0", "faux", "false", "no" };

    public static string NormalizeText(string? value) => (value ?? string.Empty).Trim();

    /// <summary>En-tête comparé sans casse, sans espaces superflus ni accents : « Numéro » devient « numero ».</summary>
    public static string NormalizeHeader(string? header)
    {
        var decomposed = NormalizeText(header).ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }

    /// <summary>Numéro : 1 à 10 caractères, lettres, chiffres et tirets, commence par une lettre ou un chiffre.</summary>
    public static bool IsValidNumber(string? number)
    {
        var value = NormalizeText(number);
        return value.Length is >= 1 and <= MaxNumberLength && NumberPattern.IsMatch(value);
    }

    /// <summary>Vrai si le texte brut commence par un caractère de formule. À tester avant tout nettoyage.</summary>
    public static bool StartsWithFormula(string? value)
    {
        var text = value ?? string.Empty;
        return FormulaStarts.Any(prefix => text.StartsWith(prefix, StringComparison.Ordinal));
    }

    /// <summary>Étage : nombre entier entre MinFloor et MaxFloor (contrainte de la base).</summary>
    public static bool TryParseFloor(string? text, out int floor)
    {
        var parsed = int.TryParse(NormalizeText(text), NumberStyles.Integer, CultureInfo.InvariantCulture, out floor);
        return parsed && floor is >= MinFloor and <= MaxFloor;
    }

    /// <summary>Actif : oui, non, 1, 0, vrai, faux (sans casse). Une case vide vaut oui.</summary>
    public static bool TryParseActive(string? text, out bool isActive)
    {
        var value = NormalizeText(text).ToLowerInvariant();
        if (Array.IndexOf(TrueWords, value) >= 0)
        {
            isActive = true;
            return true;
        }

        if (Array.IndexOf(FalseWords, value) >= 0)
        {
            isActive = false;
            return true;
        }

        isActive = false;
        return false;
    }
}
