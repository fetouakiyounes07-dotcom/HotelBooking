using System.ComponentModel.DataAnnotations;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Web.Models.Account;

/// <summary>
/// Formulaire de connexion. Volontairement peu de contrôles de forme : un échec de connexion
/// ne doit jamais indiquer si c'est l'e-mail ou le mot de passe qui est faux.
/// </summary>
public sealed class LoginViewModel
{
    [Display(Name = "Adresse e-mail")]
    [Required(ErrorMessage = "L'adresse e-mail est obligatoire.")]
    [StringLength(UserAccountRules.MaxEmailLength, ErrorMessage = "L'adresse e-mail ne doit pas dépasser {1} caractères.")]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Mot de passe")]
    [Required(ErrorMessage = "Le mot de passe est obligatoire.")]
    [StringLength(UserAccountRules.MaxPasswordLength, ErrorMessage = "Le mot de passe ne doit pas dépasser {1} caractères.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Rester connecté")]
    public bool RememberMe { get; set; }

    /// <summary>Page demandée avant la connexion. Suivie seulement si elle est locale.</summary>
    public string? ReturnUrl { get; set; }
}
