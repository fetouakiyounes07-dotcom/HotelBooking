namespace HotelBooking.Application.Email;

/// <summary>Type d'e-mail placé dans la file d'envoi.</summary>
public enum EmailJobKind
{
    /// <summary>Récapitulatif d'une réservation ; EntityId est l'identifiant de la réservation.</summary>
    ReservationConfirmation,
    /// <summary>Demande de soin confirmée ; EntityId est l'identifiant de la demande.</summary>
    SpaRequestConfirmed,
    /// <summary>Demande de soin refusée ; EntityId est l'identifiant de la demande.</summary>
    SpaRequestDeclined,
    /// <summary>Réservation de table confirmée ; EntityId est l'identifiant de la réservation de table.</summary>
    RestaurantBookingConfirmed,
    /// <summary>Réservation de table annulée ; EntityId est l'identifiant de la réservation de table.</summary>
    RestaurantBookingCancelled
}

/// <summary>
/// E-mail à envoyer en arrière-plan. Seuls le type et un identifiant sont placés dans la file :
/// le contenu (adresse, motif...) est relu en base au moment de l'envoi.
/// </summary>
public readonly record struct EmailJob(EmailJobKind Kind, int EntityId)
{
    public static EmailJob ReservationConfirmation(int reservationId)
        => new(EmailJobKind.ReservationConfirmation, reservationId);

    public static EmailJob SpaRequestConfirmed(int spaBookingRequestId)
        => new(EmailJobKind.SpaRequestConfirmed, spaBookingRequestId);

    public static EmailJob SpaRequestDeclined(int spaBookingRequestId)
        => new(EmailJobKind.SpaRequestDeclined, spaBookingRequestId);

    public static EmailJob RestaurantBookingConfirmed(int restaurantBookingId)
        => new(EmailJobKind.RestaurantBookingConfirmed, restaurantBookingId);

    public static EmailJob RestaurantBookingCancelled(int restaurantBookingId)
        => new(EmailJobKind.RestaurantBookingCancelled, restaurantBookingId);
}
