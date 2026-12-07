namespace HotelBooking.Application.Reservations;

public enum ReservationError
{
    /// <summary>Séjour sans nuit : CheckOut doit être postérieur à CheckIn.</summary>
    InvalidStay,
    RoomNotFound,
    RoomInactive,
    CustomerNotFound,
    /// <summary>Aucun adulte, nombre négatif ou capacité de la chambre dépassée.</summary>
    CapacityExceeded,
    /// <summary>Chevauchement avec une réservation occupante ou un blocage.</summary>
    RoomUnavailable
}
