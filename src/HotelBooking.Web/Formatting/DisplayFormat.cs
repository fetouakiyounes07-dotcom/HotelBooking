using System.Globalization;
using HotelBooking.Domain.Enums;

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

    public static string DateTimeUtc(DateTime utc)
        => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("d MMMM yyyy 'à' HH:mm", French);

    public static string Occupants(int adults, int children)
    {
        var text = adults > 1 ? $"{adults} adultes" : $"{adults} adulte";
        return children switch
        {
            0 => text,
            1 => $"{text}, 1 enfant",
            _ => $"{text}, {children} enfants"
        };
    }

    public static string Status(ReservationStatus status) => status switch
    {
        ReservationStatus.Pending => "En attente",
        ReservationStatus.Confirmed => "Confirmée",
        ReservationStatus.CheckedIn => "Séjour en cours",
        ReservationStatus.CheckedOut => "Séjour terminé",
        ReservationStatus.Cancelled => "Annulée",
        ReservationStatus.NoShow => "Non présenté",
        _ => status.ToString()
    };

    /// <summary>
    /// Classes de badge Bootstrap associées au statut. Le site embarque Bootstrap 5.1 : les classes
    /// text-bg-* (5.2+) n'y existent pas et laisseraient le texte blanc du badge sur fond blanc.
    /// </summary>
    public static string StatusBadge(ReservationStatus status) => status switch
    {
        ReservationStatus.Pending => "bg-warning text-dark",
        ReservationStatus.Confirmed => "bg-success",
        ReservationStatus.CheckedIn => "bg-primary",
        ReservationStatus.Cancelled or ReservationStatus.NoShow => "bg-secondary",
        _ => "bg-light text-dark"
    };
}
