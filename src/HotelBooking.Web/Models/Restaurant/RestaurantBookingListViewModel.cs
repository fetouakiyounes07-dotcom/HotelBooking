using HotelBooking.Application.Common;
using HotelBooking.Application.Restaurant;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Web.Models.Restaurant;

/// <summary>Réservations de table du client connecté, une page à la fois.</summary>
public sealed class RestaurantBookingListViewModel
{
    public const int PageSize = 10;

    public RestaurantBookingListViewModel(
        PagedResult<RestaurantBookingDto> bookings,
        DateOnly today,
        TimeOnly now,
        string? successMessage,
        string? errorMessage)
    {
        Bookings = bookings;
        Today = today;
        Now = now;
        SuccessMessage = successMessage;
        ErrorMessage = errorMessage;
    }

    public PagedResult<RestaurantBookingDto> Bookings { get; }

    /// <summary>Date et heure locales de l'hôtel, lues une fois pour toute la page.</summary>
    public DateOnly Today { get; }
    public TimeOnly Now { get; }

    /// <summary>Bandeau affiché une fois après une annulation réussie (TempData).</summary>
    public string? SuccessMessage { get; }

    /// <summary>Bandeau affiché une fois après un refus d'annulation (TempData).</summary>
    public string? ErrorMessage { get; }

    /// <summary>Le bouton « Annuler » n'est proposé que si la règle du domaine l'accepte encore.</summary>
    public bool CanCancel(RestaurantBookingDto booking)
        => RestaurantRules.CanCancelAt(booking.Status, booking.Date, booking.StartTime, Today, Now);
}
