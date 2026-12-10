using HotelBooking.Application.Restaurant;

namespace HotelBooking.Web.Models.Restaurant;

/// <summary>Détail d'une réservation de table ; JustBooked affiche le bandeau de confirmation une seule fois.</summary>
public sealed record RestaurantConfirmationViewModel(RestaurantBookingDto Booking, bool JustBooked, bool CanCancel);
