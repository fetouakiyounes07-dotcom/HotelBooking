using HotelBooking.Application.Abstractions;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Wpf.Mvvm;
using HotelBooking.Wpf.Session;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Wpf.ViewModels;

/// <summary>
/// Connexion du personnel. Le mot de passe est vérifié par IUserAccountService (PasswordHasher) ;
/// seuls les comptes Admin ouvrent le back-office (le back-office est réservé aux administrateurs).
/// Journaux : identifiant du compte uniquement, jamais l'e-mail ni le nom.
/// </summary>
public sealed class LoginViewModel : ObservableObject
{
    public const string InvalidCredentialsMessage = "Identifiant ou mot de passe incorrect.";

    public const string CustomerAccountMessage =
        "Ce compte est un compte client : le back-office est réservé au personnel de l'hôtel. " +
        "Pour vos réservations et vos demandes de soins, utilisez le site de l'hôtel.";

    public const string EmployeeAccountMessage =
        "Le back-office est réservé aux administrateurs. Si vous avez besoin d'un accès, demandez-le à l'administrateur.";

    public const string TechnicalErrorMessage =
        "Connexion impossible pour le moment (base de données injoignable). Réessayez ou prévenez l'administrateur.";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IStaffSession _session;
    private readonly ILogger<LoginViewModel> _logger;

    private string _email = string.Empty;
    private string _password = string.Empty;
    private string? _errorMessage;
    private bool _isBusy;

    public LoginViewModel(IServiceScopeFactory scopeFactory, IStaffSession session, ILogger<LoginViewModel> logger)
    {
        _scopeFactory = scopeFactory;
        _session = session;
        _logger = logger;

        LoginCommand = new AsyncRelayCommand(LoginAsync, CanLogin);
    }

    /// <summary>Levé après une connexion réussie d'un membre du personnel.</summary>
    public event EventHandler? SignedIn;

    public AsyncRelayCommand LoginCommand { get; }

    public string Email
    {
        get => _email;
        set
        {
            if (SetProperty(ref _email, value ?? string.Empty))
            {
                LoginCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>
    /// Renseigné par la vue (PasswordBox ne se lie pas). Vidé après chaque tentative ; la vue vide alors la saisie.
    /// </summary>
    public string Password
    {
        get => _password;
        set
        {
            if (SetProperty(ref _password, value ?? string.Empty))
            {
                LoginCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    public bool IsBusy
    {
        get => _isBusy;
        private set => SetProperty(ref _isBusy, value);
    }

    private bool CanLogin() => !IsBusy && !string.IsNullOrWhiteSpace(Email) && !string.IsNullOrEmpty(Password);

    private async Task LoginAsync()
    {
        ErrorMessage = null;
        IsBusy = true;
        var password = Password;

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var accounts = scope.ServiceProvider.GetRequiredService<IUserAccountService>();
            var result = await accounts.VerifyPasswordAsync(Email, password);

            if (!result.Succeeded)
            {
                // Le service journalise déjà la cause, sans l'e-mail ; le message reste générique.
                ErrorMessage = InvalidCredentialsMessage;
                return;
            }

            var user = result.User;
            if (!UserAccountRules.IsStaff(user.Role))
            {
                _logger.LogWarning(
                    "Connexion au back-office refusée : le compte {UserId} n'est pas un compte du personnel ({Role})",
                    user.Id, user.Role);
                ErrorMessage = CustomerAccountMessage;
                return;
            }

            if (user.Role != UserRole.Admin)
            {
                _logger.LogWarning(
                    "Connexion au back-office refusée : le compte {UserId} n'est pas administrateur ({Role})",
                    user.Id, user.Role);
                ErrorMessage = EmployeeAccountMessage;
                return;
            }

            _session.SignIn(new StaffUser(user.Id, $"{user.FirstName} {user.LastName}".Trim(), user.Role));
            _logger.LogInformation("Connexion au back-office du compte {UserId} ({Role})", user.Id, user.Role);

            Email = string.Empty;
            SignedIn?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec technique de la connexion au back-office");
            ErrorMessage = TechnicalErrorMessage;
        }
        finally
        {
            Password = string.Empty;
            IsBusy = false;
            LoginCommand.RaiseCanExecuteChanged();
        }
    }
}
