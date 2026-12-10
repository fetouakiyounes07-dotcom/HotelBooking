using HotelBooking.Application.Restaurant;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Web.Models.Restaurant;

/// <summary>
/// Textes affichés au client pour la réservation et l'annulation d'une table, écrits une seule fois :
/// annotations du formulaire, refus du service et bandeaux de la liste.
/// Les constantes servent aux attributs de validation, qui exigent des valeurs connues à la compilation.
/// </summary>
public static class RestaurantMessages
{
    public const string DateRequired = "Choisissez une date.";
    public const string StartTimeRequired = "Choisissez une heure.";
    public const string PartySizeRequired = "Indiquez le nombre de personnes.";

    /// <summary>
    /// Nombre de personnes hors limites. <paramref name="max"/> : capacité de la plus grande table active,
    /// lue en base (IRestaurantAvailabilityService.GetLargestActiveTableCapacityAsync).
    /// </summary>
    public static string PartySizeOutOfRange(int max)
        => $"Le nombre de personnes doit être compris entre 1 et {max}. Pour un groupe plus nombreux, contactez l'hôtel.";

    /// <summary>{1} : longueur maximale de l'attribut StringLength (RestaurantRules.MaxNotesLength).</summary>
    public const string NotesTooLong = "Les précisions ne doivent pas dépasser {1} caractères.";

    public const string Booked = "Votre table est réservée. Un e-mail de confirmation est en route.";
    public const string Cancelled = "Votre réservation est annulée. Un e-mail de confirmation est en route.";
    public const string Busy = "Le service de réservation est momentanément occupé. Réessayez dans un instant.";

    /// <summary>Message d'un refus de réservation et champ du formulaire concerné (vide : message général).</summary>
    public static (string Field, string Message) ForBooking(RestaurantBookingError error) => error switch
    {
        RestaurantBookingError.InvalidSlot =>
            (nameof(RestaurantBookingViewModel.StartTime),
                $"Choisissez l'une des heures proposées, entre {DisplayTime(RestaurantRules.ServiceStart)} et {DisplayTime(RestaurantRules.LastSlotStart)}."),
        RestaurantBookingError.SlotInPast =>
            (nameof(RestaurantBookingViewModel.StartTime),
                "Ce créneau est déjà passé. Choisissez une heure plus tardive ou un autre jour."),
        RestaurantBookingError.InvalidPartySize =>
            (nameof(RestaurantBookingViewModel.PartySize), "Il faut au moins une personne."),
        RestaurantBookingError.InvalidNotes =>
            (nameof(RestaurantBookingViewModel.Notes),
                $"Les précisions ne doivent pas dépasser {RestaurantRules.MaxNotesLength} caractères."),
        RestaurantBookingError.CustomerNotFound =>
            (string.Empty, "Votre fiche client est introuvable. Contactez la réception pour finaliser votre réservation."),
        RestaurantBookingError.NoTableLargeEnough =>
            (string.Empty, "Aucune de nos tables ne peut accueillir un groupe de cette taille. Contactez l'hôtel : nous chercherons une solution avec vous."),
        RestaurantBookingError.NoTableAvailable =>
            (string.Empty, "Toutes les tables sont prises sur ce créneau. Choisissez une autre heure ou un autre jour."),
        // TableNotFound, TableInactive, CapacityExceeded, TableUnavailable : choix de table réservé au back-office.
        _ => (string.Empty, "La réservation n'a pas pu être enregistrée.")
    };

    /// <summary>Message d'un refus d'annulation.</summary>
    public static string ForCancellation(CancelRestaurantBookingError error) => error switch
    {
        CancelRestaurantBookingError.NotFound => "Cette réservation est introuvable.",
        CancelRestaurantBookingError.NotCancellable => "Cette réservation est déjà annulée.",
        CancelRestaurantBookingError.DeadlinePassed =>
            $"Il est trop tard pour annuler en ligne : l'annulation se fait au plus tard {RestaurantRules.CancellationNoticeHours} heures avant l'heure prévue. Appelez l'hôtel.",
        _ => "L'annulation n'a pas pu être enregistrée."
    };

    private static string DisplayTime(TimeOnly time) => Formatting.DisplayFormat.Time(time);
}
