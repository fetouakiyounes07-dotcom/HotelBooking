using System.Globalization;

namespace HotelBooking.Web.Formatting;

/// <summary>
/// Formats d'affichage du front-office (fr-FR, euros), appliqués dans les vues sans changer
/// la culture de la requête (la liaison des dates reste au format ISO yyyy-MM-dd).
/// </summary>
public static class DisplayFormat
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    public static string Euros(decimal amount) => amount.ToString("C", French);

    public static string Date(DateOnly date) => date.ToString("d MMMM yyyy", French);

    public static string Nights(int nights) => nights > 1 ? $"{nights} nuits" : $"{nights} nuit";
}
