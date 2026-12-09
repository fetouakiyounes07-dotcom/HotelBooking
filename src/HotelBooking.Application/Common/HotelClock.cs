namespace HotelBooking.Application.Common;

/// <summary>
/// Date et heure locales de l'hôtel, lues depuis l'horloge injectée (heure locale du serveur).
/// Le domaine ne lit jamais l'horloge : ces valeurs lui sont passées par les services.
/// </summary>
public static class HotelClock
{
    /// <summary>Date du jour à l'hôtel.</summary>
    public static DateOnly HotelToday(this TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        return DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);
    }

    /// <summary>Date et heure locales de l'hôtel, lues en une seule fois.</summary>
    public static (DateOnly Today, TimeOnly Now) HotelNow(this TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        var local = timeProvider.GetLocalNow().DateTime;
        return (DateOnly.FromDateTime(local), TimeOnly.FromDateTime(local));
    }
}
