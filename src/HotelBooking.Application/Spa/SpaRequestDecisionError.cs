namespace HotelBooking.Application.Spa;

public enum SpaRequestDecisionError
{
    RequestNotFound,
    /// <summary>Compte inexistant, désactivé ou qui n'est pas un compte du personnel.</summary>
    StaffNotAllowed,
    /// <summary>La demande n'est plus en attente (déjà décidée ou annulée par le client).</summary>
    TransitionNotAllowed,
    /// <summary>Motif de refus trop long.</summary>
    ReasonTooLong
}
