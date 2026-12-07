using System.ComponentModel.DataAnnotations;
using System.Globalization;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Rules;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace HotelBooking.Web.Models.Reservations;

/// <summary>
/// Formulaire de réservation d'une chambre pour un séjour [CheckIn, CheckOut).
/// La chambre et les dates viennent de la recherche (champs cachés) ; seuls les occupants sont saisis.
/// Le tarif n'est jamais posté : il est lu et figé par le serveur à la création.
/// </summary>
public sealed class ReservationCreateViewModel
{
    public const int MaxOccupants = 20;

    [Required(ErrorMessage = "La chambre est obligatoire.")]
    public int? RoomId { get; set; }

    [Display(Name = "Arrivée")]
    [Required(ErrorMessage = "La date d'arrivée est obligatoire.")]
    public DateOnly? CheckIn { get; set; }

    [Display(Name = "Départ")]
    [Required(ErrorMessage = "La date de départ est obligatoire.")]
    public DateOnly? CheckOut { get; set; }

    [Display(Name = "Adultes")]
    [Range(1, MaxOccupants, ErrorMessage = "Le nombre d'adultes doit être compris entre {1} et {2}.")]
    public int Adults { get; set; } = 1;

    [Display(Name = "Enfants")]
    [Range(0, MaxOccupants, ErrorMessage = "Le nombre d'enfants doit être compris entre {1} et {2}.")]
    public int Children { get; set; }

    /// <summary>Chambre demandée ; null si elle n'existe pas.</summary>
    [BindNever]
    public RoomSummaryDto? Room { get; set; }

    /// <summary>Faux quand la réservation est impossible en l'état (dates, chambre) : le formulaire n'est pas proposé.</summary>
    [BindNever]
    public bool CanSubmit { get; set; }

    [BindNever]
    public bool HasValidStay => CheckIn is { } checkIn && CheckOut is { } checkOut
        && ReservationRules.IsValidStay(checkIn, checkOut);

    [BindNever]
    public int Nights => HasValidStay ? ReservationRules.CountNights(CheckIn!.Value, CheckOut!.Value) : 0;

    /// <summary>Total indicatif au tarif courant ; le montant définitif est figé à la création.</summary>
    [BindNever]
    public decimal? EstimatedTotal => Room is { } room && HasValidStay
        ? ReservationRules.ComputeTotal(room.PricePerNight, CheckIn!.Value, CheckOut!.Value)
        : null;

    /// <summary>Retour à la recherche avec les mêmes dates.</summary>
    public Dictionary<string, string> SearchRouteValues()
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (CheckIn is { } checkIn)
        {
            values["CheckIn"] = checkIn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        if (CheckOut is { } checkOut)
        {
            values["CheckOut"] = checkOut.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        return values;
    }
}
