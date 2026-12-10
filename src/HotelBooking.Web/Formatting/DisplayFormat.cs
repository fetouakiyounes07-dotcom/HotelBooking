using System.Globalization;
using HotelBooking.Domain.Enums;

namespace HotelBooking.Web.Formatting;

/// <summary>
/// Formats d'affichage du front-office (fr-FR ; euros pour les chambres, dirhams pour le spa), appliqués dans les vues sans changer
/// la culture de la requête (la liaison des dates reste au format ISO yyyy-MM-dd).
/// </summary>
public static class DisplayFormat
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    public static string Euros(decimal amount) => amount.ToString("C", French);

    /// <summary>Libellé affiché à la place d'un tarif de spa nul : jamais « 0,00 € ».</summary>
    public const string OnRequest = "Sur demande";

    /// <summary>Tarif d'une prestation du spa : « Sur demande » si le prix est 0, sinon le montant en euros.</summary>
    public static string SpaPrice(decimal price) => price == 0m ? OnRequest : Dirhams(price);

    /// <summary>Montant en dirhams marocains (MAD), entier si possible : « 350 MAD ».</summary>
    public static string Dirhams(decimal amount)
        => amount == decimal.Truncate(amount)
            ? string.Create(French, $"{amount:N0} MAD")
            : string.Create(French, $"{amount:N2} MAD");

    public static string Date(DateOnly date) => date.ToString("d MMMM yyyy", French);

    public static string Nights(int nights) => nights > 1 ? $"{nights} nuits" : $"{nights} nuit";

    /// <summary>Durée lisible : « 45 min », « 1 h », « 1 h 30 ».</summary>
    public static string Duration(int minutes)
    {
        if (minutes < 60)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{minutes} min");
        }

        var hours = minutes / 60;
        var rest = minutes % 60;
        return rest == 0
            ? string.Create(CultureInfo.InvariantCulture, $"{hours} h")
            : string.Create(CultureInfo.InvariantCulture, $"{hours} h {rest:00}");
    }

    /// <summary>Durée ISO 8601 pour l'attribut datetime de &lt;time&gt; : « PT90M ».</summary>
    public static string IsoDuration(int minutes)
        => string.Create(CultureInfo.InvariantCulture, $"PT{minutes}M");

    public static string ServiceCount(int count) => count switch
    {
        0 => "Aucune prestation pour le moment",
        1 => "1 prestation",
        _ => $"{count} prestations"
    };

    /// <summary>Heure au format français : « 14:30 ».</summary>
    public static string Time(TimeOnly time) => time.ToString("HH:mm", French);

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

    public static string SpaStatus(SpaRequestStatus status) => status switch
    {
        SpaRequestStatus.Pending => "En attente de confirmation",
        SpaRequestStatus.Confirmed => "Confirmée",
        SpaRequestStatus.Declined => "Refusée",
        SpaRequestStatus.Cancelled => "Annulée",
        _ => status.ToString()
    };

    /// <summary>
    /// Classes de badge (Bootstrap 5.1) d'une demande de soin. Contrastes texte/fond :
    /// #212529 sur #ffc107 (11,1:1), blanc sur #198754 (4,53:1), sur #dc3545 (4,53:1), sur #6c757d (4,69:1).
    /// </summary>
    public static string SpaStatusBadge(SpaRequestStatus status) => status switch
    {
        SpaRequestStatus.Pending => "bg-warning text-dark",
        SpaRequestStatus.Confirmed => "bg-success",
        SpaRequestStatus.Declined => "bg-danger",
        SpaRequestStatus.Cancelled => "bg-secondary",
        _ => "bg-light text-dark"
    };

    /// <summary>Nombre de personnes : « 1 personne », « 4 personnes ».</summary>
    public static string Persons(int count) => count > 1 ? $"{count} personnes" : $"{count} personne";

    /// <summary>Créneau du restaurant, début et fin : « 19:30 – 21:00 ».</summary>
    public static string RestaurantSlot(TimeOnly start)
        => $"{Time(start)} – {Time(Domain.Rules.RestaurantRules.SlotEnd(start))}";

    public static string RestaurantStatus(RestaurantBookingStatus status) => status switch
    {
        RestaurantBookingStatus.Confirmed => "Confirmée",
        RestaurantBookingStatus.Cancelled => "Annulée",
        _ => status.ToString()
    };

    /// <summary>Classes de badge (Bootstrap 5.1) : blanc sur #198754 (4,53:1), sur #6c757d (4,69:1).</summary>
    public static string RestaurantStatusBadge(RestaurantBookingStatus status) => status switch
    {
        RestaurantBookingStatus.Confirmed => "bg-success",
        RestaurantBookingStatus.Cancelled => "bg-secondary",
        _ => "bg-light text-dark"
    };
}
