using System.ComponentModel.DataAnnotations;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Web.Models.Account;

/// <summary>
/// Formulaire d'inscription. Les bornes viennent des règles du domaine ; le service d'inscription
/// applique ensuite ces mêmes règles côté serveur.
/// </summary>
public sealed class RegisterViewModel
{
    [Display(Name = "Prénom")]
    [Required(ErrorMessage = "Le prénom est obligatoire.")]
    [StringLength(CustomerRules.MaxNameLength, ErrorMessage = "Le prénom ne doit pas dépasser {1} caractères.")]
    public string FirstName { get; set; } = string.Empty;

    [Display(Name = "Nom")]
    [Required(ErrorMessage = "Le nom est obligatoire.")]
    [StringLength(CustomerRules.MaxNameLength, ErrorMessage = "Le nom ne doit pas dépasser {1} caractères.")]
    public string LastName { get; set; } = string.Empty;

    [Display(Name = "Adresse e-mail")]
    [Required(ErrorMessage = "L'adresse e-mail est obligatoire.")]
    [EmailAddress(ErrorMessage = "L'adresse e-mail n'est pas valide.")]
    [StringLength(UserAccountRules.MaxEmailLength, ErrorMessage = "L'adresse e-mail ne doit pas dépasser {1} caractères.")]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Téléphone")]
    [Required(ErrorMessage = "Le téléphone est obligatoire.")]
    [Phone(ErrorMessage = "Le numéro de téléphone n'est pas valide.")]
    [StringLength(CustomerRules.MaxPhoneLength, MinimumLength = CustomerRules.MinPhoneLength,
        ErrorMessage = "Le téléphone doit contenir entre {2} et {1} caractères.")]
    public string Phone { get; set; } = string.Empty;

    [Display(Name = "Mot de passe")]
    [Required(ErrorMessage = "Le mot de passe est obligatoire.")]
    [StringLength(UserAccountRules.MaxPasswordLength, MinimumLength = UserAccountRules.MinPasswordLength,
        ErrorMessage = "Le mot de passe doit contenir entre {2} et {1} caractères.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Confirmation du mot de passe")]
    [Required(ErrorMessage = "La confirmation du mot de passe est obligatoire.")]
    [Compare(nameof(Password), ErrorMessage = "Les deux mots de passe ne correspondent pas.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;
}
