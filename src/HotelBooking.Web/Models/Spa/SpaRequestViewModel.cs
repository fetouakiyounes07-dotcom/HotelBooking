using System.ComponentModel.DataAnnotations;
using HotelBooking.Application.Spa;
using HotelBooking.Domain.Rules;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace HotelBooking.Web.Models.Spa;

/// <summary>
/// Page d'une prestation du spa avec le formulaire de demande de soin.
/// La prestation vient de la route ; seuls la date, l'heure et les précisions sont saisies.
/// </summary>
public sealed class SpaRequestViewModel
{
    [Display(Name = "Date souhaitée")]
    [Required(ErrorMessage = "La date souhaitée est obligatoire.")]
    public DateOnly? RequestedDate { get; set; }

    [Display(Name = "Heure souhaitée")]
    [Required(ErrorMessage = "L'heure souhaitée est obligatoire.")]
    public TimeOnly? RequestedTime { get; set; }

    [Display(Name = "Précisions (facultatif)")]
    [StringLength(SpaBookingRules.MaxNotesLength, ErrorMessage = "Les précisions ne doivent pas dépasser {1} caractères.")]
    public string? Notes { get; set; }

    /// <summary>Prestation demandée ; null si elle n'existe pas.</summary>
    [BindNever]
    public SpaServiceDetailDto? Service { get; set; }

    /// <summary>Date du jour à l'hôtel : borne minimale du champ date.</summary>
    [BindNever]
    public DateOnly Today { get; set; }
}
