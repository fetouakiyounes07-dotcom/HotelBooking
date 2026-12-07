namespace HotelBooking.Application.Reservations;

/// <summary>Demande de réservation. Le tarif n'en fait pas partie : il est lu et figé par le serveur.</summary>
public sealed record CreateReservationRequest(
    int CustomerId,
    int RoomId,
    DateOnly CheckIn,
    DateOnly CheckOut,
    int Adults,
    int Children);
