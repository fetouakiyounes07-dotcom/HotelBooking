using HotelBooking.Application.Common;
using HotelBooking.Application.Reservations;

namespace HotelBooking.Web.Models.Reservations;

/// <summary>Historique des réservations du client connecté, une page à la fois.</summary>
public sealed class ReservationListViewModel
{
    public const int PageSize = 10;

    public ReservationListViewModel(PagedResult<ReservationDto> reservations)
    {
        Reservations = reservations;
    }

    public PagedResult<ReservationDto> Reservations { get; }
}
