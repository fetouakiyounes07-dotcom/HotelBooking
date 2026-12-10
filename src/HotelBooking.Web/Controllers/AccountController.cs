using System.Globalization;
using System.Security.Claims;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Accounts;
using HotelBooking.Domain.Rules;
using HotelBooking.Web.Models.Account;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.Web.Controllers;

/// <summary>
/// Inscription, connexion et déconnexion des clients (authentification par cookie).
/// Logs : identifiant du compte uniquement, jamais d'e-mail ni de mot de passe.
/// </summary>
public sealed class AccountController : Controller
{
    /// <summary>Message unique pour tout échec de connexion : ne dit jamais si l'e-mail ou le mot de passe est faux.</summary>
    public const string GenericLoginError = "E-mail ou mot de passe incorrect.";

    private readonly IRegistrationService _registration;
    private readonly IUserAccountService _userAccounts;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        IRegistrationService registration,
        IUserAccountService userAccounts,
        ILogger<AccountController> logger)
    {
        _registration = registration;
        _userAccounts = userAccounts;
        _logger = logger;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToHome();
        }

        return View(new RegisterViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _registration.RegisterCustomerAsync(
            new RegisterCustomerRequest(model.Email, model.Password, model.FirstName, model.LastName, model.Phone),
            cancellationToken);

        if (!result.Succeeded)
        {
            AddRegistrationError(result.Error.Value);
            return View(model);
        }

        await SignInAsync(result.User, isPersistent: false);
        _logger.LogInformation("Compte {UserId} inscrit et connecté", result.User.Id);
        return RedirectToHome();
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToLocal(returnUrl);
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _userAccounts.VerifyPasswordAsync(model.Email, model.Password, cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, GenericLoginError);
            return View(model);
        }

        await SignInAsync(result.User, model.RememberMe);
        _logger.LogInformation("Compte {UserId} connecté", result.User.Id);
        return RedirectToLocal(model.ReturnUrl);
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        _logger.LogInformation("Compte {UserId} déconnecté", userId);
        return RedirectToHome();
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    private Task SignInAsync(UserDto user, bool isPersistent)
    {
        // Pas d'e-mail dans le cookie : identifiant, nom affiché et rôle suffisent.
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString(CultureInfo.InvariantCulture)),
            new Claim(ClaimTypes.Name, $"{user.FirstName} {user.LastName}"),
            new Claim(ClaimTypes.Role, user.Role.ToString())
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

        return HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = isPersistent });
    }

    private void AddRegistrationError(RegistrationError error)
    {
        var (key, message) = error switch
        {
            RegistrationError.InvalidEmail =>
                (nameof(RegisterViewModel.Email), "L'adresse e-mail n'est pas valide."),
            RegistrationError.EmailAlreadyUsed =>
                (nameof(RegisterViewModel.Email), "Cette adresse ne peut pas être utilisée. Si vous avez déjà un compte, connectez-vous ; sinon, essayez une autre adresse."),
            RegistrationError.PasswordTooShort =>
                (nameof(RegisterViewModel.Password),
                    $"Le mot de passe doit contenir au moins {UserAccountRules.MinPasswordLength} caractères."),
            RegistrationError.PasswordTooLong =>
                (nameof(RegisterViewModel.Password),
                    $"Le mot de passe ne doit pas dépasser {UserAccountRules.MaxPasswordLength} caractères."),
            RegistrationError.NameRequired =>
                (string.Empty,
                    $"Le prénom et le nom sont obligatoires ({CustomerRules.MaxNameLength} caractères au maximum)."),
            RegistrationError.InvalidPhone =>
                (nameof(RegisterViewModel.Phone), "Le numéro de téléphone n'est pas valide."),
            _ => (string.Empty, "L'inscription a échoué.")
        };

        ModelState.AddModelError(key, message);
    }

    private IActionResult RedirectToLocal(string? returnUrl)
        => !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToHome();

    private RedirectToActionResult RedirectToHome()
        => RedirectToAction(nameof(HomeController.Index), "Home");
}
