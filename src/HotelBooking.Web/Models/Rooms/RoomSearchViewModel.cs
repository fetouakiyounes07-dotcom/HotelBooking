using System.ComponentModel.DataAnnotations;
using System.Globalization;
using HotelBooking.Application.Availability;
using HotelBooking.Application.Common;
using HotelBooking.Application.Rooms;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace HotelBooking.Web.Models.Rooms;

/// <summary>
/// Recherche de chambres libres, lue depuis la query string (formulaire GET).
/// Les règles de séjour (au moins une nuit, arrivée non passée) sont appliquées par le contrôleur
/// via ReservationRules ; les annotations ne couvrent que la présence et les bornes de saisie.
/// </summary>
public sealed class RoomSearchViewModel
{
    public const int PageSize = 10;
    public const int MaxGuests = 20;

    [Display(Name = "Arrivée")]
    [Required(ErrorMessage = "La date d'arrivée est obligatoire.")]
    public DateOnly? CheckIn { get; set; }

    [Display(Name = "Départ")]
    [Required(ErrorMessage = "La date de départ est obligatoire.")]
    public DateOnly? CheckOut { get; set; }

    [Display(Name = "Type de chambre")]
    public int? RoomTypeId { get; set; }

    [Display(Name = "Personnes")]
    [Range(1, MaxGuests, ErrorMessage = "Le nombre de personnes doit être compris entre {1} et {2}.")]
    public int Guests { get; set; } = 1;

    [Range(1, int.MaxValue, ErrorMessage = "Numéro de page invalide.")]
    public int Page { get; set; } = 1;

    /// <summary>Types proposés dans la liste déroulante.</summary>
    [BindNever]
    public IReadOnlyList<RoomTypeDto> RoomTypes { get; set; } = Array.Empty<RoomTypeDto>();

    /// <summary>Résultats de la recherche ; null tant qu'aucune recherche valide n'a été faite.</summary>
    [BindNever]
    public PagedResult<AvailableRoomDto>? Results { get; set; }

    /// <summary>Nombre de nuits du séjour recherché (renseigné avec les résultats).</summary>
    [BindNever]
    public int Nights { get; set; }

    /// <summary>Filtres courants, au format de la query string, pour construire les liens de pagination.</summary>
    public Dictionary<string, string> ToRouteValues()
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [nameof(Guests)] = Guests.ToString(CultureInfo.InvariantCulture)
        };

        if (CheckIn is { } checkIn)
        {
            values[nameof(CheckIn)] = checkIn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        if (CheckOut is { } checkOut)
        {
            values[nameof(CheckOut)] = checkOut.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        if (RoomTypeId is { } roomTypeId)
        {
            values[nameof(RoomTypeId)] = roomTypeId.ToString(CultureInfo.InvariantCulture);
        }

        return values;
    }
}
