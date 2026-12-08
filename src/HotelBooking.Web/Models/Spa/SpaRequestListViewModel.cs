using HotelBooking.Application.Common;
using HotelBooking.Application.Spa;

namespace HotelBooking.Web.Models.Spa;

/// <summary>Demandes de soin du client connecté, une page à la fois.</summary>
public sealed class SpaRequestListViewModel
{
    public const int PageSize = 10;

    public SpaRequestListViewModel(PagedResult<SpaBookingRequestDto> requests, bool justSent)
    {
        Requests = requests;
        JustSent = justSent;
    }

    public PagedResult<SpaBookingRequestDto> Requests { get; }

    /// <summary>Vrai juste après l'envoi d'une demande : affiche le message de confirmation une fois.</summary>
    public bool JustSent { get; }
}
