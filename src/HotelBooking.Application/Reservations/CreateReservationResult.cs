using System.Diagnostics.CodeAnalysis;

namespace HotelBooking.Application.Reservations;

public sealed class CreateReservationResult
{
    private CreateReservationResult(ReservationDto? reservation, ReservationError? error)
    {
        Reservation = reservation;
        Error = error;
    }

    /// <summary>Réservation créée, avec sa référence et ses montants figés. Null en cas d'échec.</summary>
    public ReservationDto? Reservation { get; }

    /// <summary>Motif du refus. Null en cas de succès.</summary>
    public ReservationError? Error { get; }

    [MemberNotNullWhen(true, nameof(Reservation))]
    [MemberNotNullWhen(false, nameof(Error))]
    public bool Succeeded => Reservation is not null;

    public static CreateReservationResult Success(ReservationDto reservation)
        => new(reservation ?? throw new ArgumentNullException(nameof(reservation)), null);

    public static CreateReservationResult Failure(ReservationError error) => new(null, error);
}
