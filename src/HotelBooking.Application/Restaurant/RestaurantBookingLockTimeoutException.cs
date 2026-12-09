namespace HotelBooking.Application.Restaurant;

/// <summary>
/// Le verrou qui sérialise les réservations et annulations de table n'a pas été obtenu dans le délai imparti.
/// Signale un incident (transaction anormalement longue), pas un refus métier : l'opération n'a rien modifié.
/// </summary>
public sealed class RestaurantBookingLockTimeoutException : TimeoutException
{
    public RestaurantBookingLockTimeoutException(int timeoutMilliseconds)
        : base($"Le verrou des réservations de table n'a pas été obtenu en {timeoutMilliseconds} ms.")
    {
        TimeoutMilliseconds = timeoutMilliseconds;
    }

    public int TimeoutMilliseconds { get; }
}
