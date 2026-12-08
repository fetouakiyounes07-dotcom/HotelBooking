using HotelBooking.Application.Reservations;

namespace HotelBooking.Web.Models.Reservations;

/// <summary>Bloc « Mes réservations » de l'accueil.</summary>
public sealed record NextReservationViewModel(NextReservationViewer Viewer, ReservationDto? Next);

public enum NextReservationViewer
{
    /// <summary>Visiteur non connecté : invitation à créer un compte.</summary>
    Visitor,

    /// <summary>Client connecté avec une fiche client : prochaine réservation éventuelle.</summary>
    Customer
}
