namespace HotelBooking.Domain.Rules;

/// <summary>Règles communes aux textes libres saisis par les clients ou le personnel.</summary>
public static class TextRules
{
    /// <summary>Texte facultatif nettoyé : espaces de début et de fin retirés, null si vide.</summary>
    public static string? NormalizeOptional(string? text)
        => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
