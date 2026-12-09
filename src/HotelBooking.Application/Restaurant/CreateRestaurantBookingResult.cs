using System.Diagnostics.CodeAnalysis;

namespace HotelBooking.Application.Restaurant;

public sealed class CreateRestaurantBookingResult
{
    private CreateRestaurantBookingResult(RestaurantBookingDto? booking, RestaurantBookingError? error)
    {
        Booking = booking;
        Error = error;
    }

    /// <summary>Réservation créée, avec sa référence RB. Null en cas d'échec.</summary>
    public RestaurantBookingDto? Booking { get; }

    /// <summary>Motif du refus. Null en cas de succès.</summary>
    public RestaurantBookingError? Error { get; }

    [MemberNotNullWhen(true, nameof(Booking))]
    [MemberNotNullWhen(false, nameof(Error))]
    public bool Succeeded => Booking is not null;

    public static CreateRestaurantBookingResult Success(RestaurantBookingDto booking)
        => new(booking ?? throw new ArgumentNullException(nameof(booking)), null);

    public static CreateRestaurantBookingResult Failure(RestaurantBookingError error) => new(null, error);
}
