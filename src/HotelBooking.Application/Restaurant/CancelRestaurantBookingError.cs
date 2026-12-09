namespace HotelBooking.Application.Restaurant;

public enum CancelRestaurantBookingError
{
    /// <summary>Réservation inexistante ou appartenant à un autre client.</summary>
    NotFound,
    /// <summary>Réservation déjà annulée.</summary>
    NotCancellable,
    /// <summary>Moins de RestaurantRules.CancellationNoticeHours avant le créneau.</summary>
    DeadlinePassed
}
