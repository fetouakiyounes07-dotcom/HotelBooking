using HotelBooking.Wpf.Mvvm;
using HotelBooking.Wpf.Session;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Wpf.ViewModels;

/// <summary>
/// Fenêtre principale : écran de connexion tant que personne n'est connecté, puis écran « Demandes de soins ».
/// Chaque connexion repart de ViewModels neufs (aucune donnée de la session précédente ne reste affichée).
/// </summary>
public sealed class MainViewModel : ObservableObject
{
    private readonly Func<LoginViewModel> _createLogin;
    private readonly Func<SpaRequestsViewModel> _createSpaRequests;
    private readonly IStaffSession _session;
    private readonly ILogger<MainViewModel> _logger;

    private ObservableObject _currentView = null!;

    public MainViewModel(
        Func<LoginViewModel> createLogin,
        Func<SpaRequestsViewModel> createSpaRequests,
        IStaffSession session,
        ILogger<MainViewModel> logger)
    {
        _createLogin = createLogin;
        _createSpaRequests = createSpaRequests;
        _session = session;
        _logger = logger;

        LogoutCommand = new RelayCommand(Logout, () => IsSignedIn);
        ShowLogin();
    }

    public RelayCommand LogoutCommand { get; }

    /// <summary>ViewModel de l'écran affiché (LoginViewModel ou SpaRequestsViewModel).</summary>
    public ObservableObject CurrentView
    {
        get => _currentView;
        private set => SetProperty(ref _currentView, value);
    }

    public bool IsSignedIn => _session.Current is not null;

    public string? StaffDisplayName => _session.Current?.DisplayName;

    /// <summary>Tâche du premier chargement de la liste après connexion (attendue par les tests).</summary>
    public Task SpaRequestsLoading { get; private set; } = Task.CompletedTask;

    private void ShowLogin()
    {
        if (_currentView is LoginViewModel previous)
        {
            previous.SignedIn -= OnSignedIn;
        }

        var login = _createLogin();
        login.SignedIn += OnSignedIn;
        CurrentView = login;
        RaiseSessionChanged();
    }

    private void OnSignedIn(object? sender, EventArgs e)
    {
        if (sender is LoginViewModel login)
        {
            login.SignedIn -= OnSignedIn;
        }

        var spaRequests = _createSpaRequests();
        CurrentView = spaRequests;
        RaiseSessionChanged();
        SpaRequestsLoading = spaRequests.LoadAsync(1);
    }

    private void Logout()
    {
        var userId = _session.Current?.UserId;
        _session.SignOut();
        _logger.LogInformation("Déconnexion du back-office du compte {UserId}", userId);
        ShowLogin();
    }

    private void RaiseSessionChanged()
    {
        OnPropertyChanged(nameof(IsSignedIn));
        OnPropertyChanged(nameof(StaffDisplayName));
        LogoutCommand.RaiseCanExecuteChanged();
    }
}
