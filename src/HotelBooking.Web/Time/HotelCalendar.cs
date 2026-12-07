namespace HotelBooking.Web.Time;

public static class HotelCalendar
{
    /// <summary>Date du jour à l'hôtel : date locale du serveur.</summary>
    public static DateOnly HotelToday(this TimeProvider timeProvider)
        => DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);
}
