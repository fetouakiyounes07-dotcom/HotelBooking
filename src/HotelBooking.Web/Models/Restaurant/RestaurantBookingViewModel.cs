using System.ComponentModel.DataAnnotations;
using HotelBooking.Domain.Rules;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace HotelBooking.Web.Models.Restaurant;

/// <summary>
/// Formulaire de réservation d'une table. Le client choisit la date, le créneau et le nombre de personnes ;
/// la table est attribuée par le service. Le téléphone n'est pas saisi : il est repris de la fiche client.
/// </summary>
public sealed class RestaurantBookingViewModel
{
    [Display(Name = "Date")]
    [Required(ErrorMessage = RestaurantMessages.DateRequired)]
    public DateOnly? Date { get; set; }

    [Display(Name = "Heure")]
    [Required(ErrorMessage = RestaurantMessages.StartTimeRequired)]
    public TimeOnly? StartTime { get; set; }

    [Display(Name = "Nombre de personnes")]
    [Required(ErrorMessage = RestaurantMessages.PartySizeRequired)]
    public int? PartySize { get; set; } = 2;

    [Display(Name = "Précisions (facultatif)")]
    [StringLength(RestaurantRules.MaxNotesLength, ErrorMessage = RestaurantMessages.NotesTooLong)]
    public string? Notes { get; set; }

    /// <summary>Date du jour à l'hôtel : borne minimale du champ date.</summary>
    [BindNever]
    public DateOnly Today { get; set; }

    /// <summary>
    /// Limite du nombre de personnes : capacité de la plus grande table active, lue en base à chaque affichage
    /// (bornes du champ et validation côté serveur). Null s'il n'y a aucune table active.
    /// </summary>
    [BindNever]
    public int? MaxPartySize { get; set; }

    /// <summary>Téléphone de la fiche client (Customer.Phone), affiché pour information ; null si absent.</summary>
    [BindNever]
    public string? ContactPhone { get; set; }

    /// <summary>Débuts de créneau proposés : RestaurantRules.SlotStarts.</summary>
    public static IReadOnlyList<TimeOnly> Slots => RestaurantRules.SlotStarts;
}
