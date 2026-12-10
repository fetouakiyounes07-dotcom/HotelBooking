namespace HotelBooking.Application.Spa;

public enum SpaBookingRequestError
{
    /// <summary>Date souhaitée antérieure à la date du jour.</summary>
    DateInPast,
    /// <summary>Heure souhaitée hors de la plage 09:00 – 19:30.</summary>
    OutsideOpeningHours,
    /// <summary>Précisions trop longues.</summary>
    NotesTooLong,
    ServiceNotFound,
    /// <summary>Prestation retirée du catalogue.</summary>
    ServiceInactive,
    CustomerNotFound
}
