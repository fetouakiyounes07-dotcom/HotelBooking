using System.Diagnostics.CodeAnalysis;

namespace HotelBooking.Application.Restaurant;

public sealed class CancelRestaurantBookingResult
{
    private CancelRestaurantBookingResult(DateTime? cancelledAtUtc, CancelRestaurantBookingError? error)
    {
        CancelledAtUtc = cancelledAtUtc;
        Error = error;
    }

    /// <summary>Date de l'annulation (UTC). Null en cas d'échec.</summary>
    public DateTime? CancelledAtUtc { get; }

    /// <summary>Motif du refus. Null en cas de succès.</summary>
    public CancelRestaurantBookingError? Error { get; }

    [MemberNotNullWhen(true, nameof(CancelledAtUtc))]
    [MemberNotNullWhen(false, nameof(Error))]
    public bool Succeeded => CancelledAtUtc is not null;

    public static CancelRestaurantBookingResult Success(DateTime cancelledAtUtc) => new(cancelledAtUtc, null);

    public static CancelRestaurantBookingResult Failure(CancelRestaurantBookingError error) => new(null, error);
}
