using HotelBooking.Wpf.Mvvm;
using HotelBooking.Wpf.Session;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Wpf.ViewModels;

/// <summary>
/// Fenêtre principale : écran de connexion tant que personne n'est connecté, puis les écrans du personnel
/// (demandes de soins, tables du restaurant). Chaque écran repart de ViewModels neufs : aucune donnée
/// de la session précédente ne reste affichée.
/// </summary>
public sealed class MainViewModel : ObservableObject
{
    private readonly Func<LoginViewModel> _createLogin;
    private readonly Func<SpaRequestsViewModel> _createSpaRequests;
    private readonly Func<RestaurantTablesViewModel> _createRestaurantTables;
    private readonly Func<CustomersViewModel> _createCustomers;
    private readonly Func<ReservationsViewModel> _createReservations;
    private readonly Func<RoomTypesViewModel> _createRoomTypes;
    private readonly Func<RoomAvailabilityViewModel> _createRoomAvailability;
    private readonly Func<PaymentsViewModel> _createPayments;
    private readonly Func<DashboardViewModel> _createDashboard;
    private readonly Func<StaffViewModel> _createStaff;
    private readonly Func<ImportViewModel> _createImport;
    private readonly IStaffSession _session;
    private readonly ILogger<MainViewModel> _logger;

    private ObservableObject _currentView = null!;

    public MainViewModel(
        Func<LoginViewModel> createLogin,
        Func<SpaRequestsViewModel> createSpaRequests,
        Func<RestaurantTablesViewModel> createRestaurantTables,
        Func<CustomersViewModel> createCustomers,
        Func<ReservationsViewModel> createReservations,
        Func<RoomTypesViewModel> createRoomTypes,
        Func<RoomAvailabilityViewModel> createRoomAvailability,
        Func<PaymentsViewModel> createPayments,
        Func<DashboardViewModel> createDashboard,
        Func<StaffViewModel> createStaff,
        Func<ImportViewModel> createImport,
        IStaffSession session,
        ILogger<MainViewModel> logger)
    {
        _createLogin = createLogin;
        _createSpaRequests = createSpaRequests;
        _createRestaurantTables = createRestaurantTables;
        _createCustomers = createCustomers;
        _createReservations = createReservations;
        _createRoomTypes = createRoomTypes;
        _createRoomAvailability = createRoomAvailability;
        _createPayments = createPayments;
        _createDashboard = createDashboard;
        _createStaff = createStaff;
        _createImport = createImport;
        _session = session;
        _logger = logger;

        LogoutCommand = new RelayCommand(Logout, () => IsSignedIn);
        ShowSpaRequestsCommand = new RelayCommand(ShowSpaRequests, () => IsSignedIn);
        ShowRestaurantTablesCommand = new RelayCommand(ShowRestaurantTables, () => IsSignedIn);
        ShowCustomersCommand = new RelayCommand(ShowCustomers, () => IsSignedIn);
        ShowReservationsCommand = new RelayCommand(ShowReservations, () => IsSignedIn);
        ShowRoomTypesCommand = new RelayCommand(ShowRoomTypes, () => IsSignedIn);
        ShowRoomAvailabilityCommand = new RelayCommand(ShowRoomAvailability, () => IsSignedIn);
        ShowPaymentsCommand = new RelayCommand(ShowPayments, () => IsSignedIn);
        ShowDashboardCommand = new RelayCommand(ShowDashboard, () => IsSignedIn);
        ShowStaffCommand = new RelayCommand(ShowStaff, () => IsSignedIn);
        ShowImportCommand = new RelayCommand(ShowImport, () => IsSignedIn);
        ShowLogin();
    }

    public RelayCommand LogoutCommand { get; }
    public RelayCommand ShowSpaRequestsCommand { get; }
    public RelayCommand ShowRestaurantTablesCommand { get; }
    public RelayCommand ShowCustomersCommand { get; }
    public RelayCommand ShowReservationsCommand { get; }
    public RelayCommand ShowRoomTypesCommand { get; }
    public RelayCommand ShowRoomAvailabilityCommand { get; }
    public RelayCommand ShowPaymentsCommand { get; }
    public RelayCommand ShowDashboardCommand { get; }
    public RelayCommand ShowStaffCommand { get; }
    public RelayCommand ShowImportCommand { get; }

    /// <summary>ViewModel de l'écran affiché.</summary>
    public ObservableObject CurrentView
    {
        get => _currentView;
        private set => SetProperty(ref _currentView, value);
    }

    public bool IsSignedIn => _session.Current is not null;

    public string? StaffDisplayName => _session.Current?.DisplayName;

    /// <summary>Tâche du premier chargement de la liste des demandes (attendue par les tests).</summary>
    public Task SpaRequestsLoading { get; private set; } = Task.CompletedTask;

    /// <summary>Tâche du premier chargement des tables (attendue par les tests).</summary>
    public Task RestaurantTablesLoading { get; private set; } = Task.CompletedTask;

    /// <summary>Tâche du premier chargement des clients (attendue par les tests).</summary>
    public Task CustomersLoading { get; private set; } = Task.CompletedTask;

    /// <summary>Tâche du premier chargement des réservations (attendue par les tests).</summary>
    public Task ReservationsLoading { get; private set; } = Task.CompletedTask;

    /// <summary>Tâche du premier chargement des types de chambre (attendue par les tests).</summary>
    public Task RoomTypesLoading { get; private set; } = Task.CompletedTask;

    /// <summary>Tâche du premier chargement des chambres et disponibilités (attendue par les tests).</summary>
    public Task RoomAvailabilityLoading { get; private set; } = Task.CompletedTask;

    /// <summary>Tâche du premier chargement des paiements et alertes (attendue par les tests).</summary>
    public Task PaymentsLoading { get; private set; } = Task.CompletedTask;

    /// <summary>Tâche du premier chargement du tableau de bord (attendue par les tests).</summary>
    public Task DashboardLoading { get; private set; } = Task.CompletedTask;

    /// <summary>Tâche du premier chargement de la liste du personnel (attendue par les tests).</summary>
    public Task StaffLoading { get; private set; } = Task.CompletedTask;

    public void ShowSpaRequests()
    {
        if (!IsSignedIn)
        {
            return;
        }

        var screen = _createSpaRequests();
        CurrentView = screen;
        SpaRequestsLoading = screen.LoadAsync(1);
    }

    public void ShowRestaurantTables()
    {
        if (!IsSignedIn)
        {
            return;
        }

        var screen = _createRestaurantTables();
        CurrentView = screen;
        RestaurantTablesLoading = screen.LoadAsync();
    }

    public void ShowCustomers()
    {
        if (!IsSignedIn)
        {
            return;
        }

        var screen = _createCustomers();
        CurrentView = screen;
        CustomersLoading = screen.LoadAsync(1);
    }

    public void ShowReservations()
    {
        if (!IsSignedIn)
        {
            return;
        }

        var screen = _createReservations();
        CurrentView = screen;
        ReservationsLoading = screen.LoadAsync(1);
    }

    public void ShowRoomTypes()
    {
        if (!IsSignedIn)
        {
            return;
        }

        var screen = _createRoomTypes();
        CurrentView = screen;
        RoomTypesLoading = screen.LoadAsync();
    }

    public void ShowRoomAvailability()
    {
        if (!IsSignedIn)
        {
            return;
        }

        var screen = _createRoomAvailability();
        CurrentView = screen;
        RoomAvailabilityLoading = screen.LoadAsync();
    }

    public void ShowPayments()
    {
        if (!IsSignedIn)
        {
            return;
        }

        var screen = _createPayments();
        CurrentView = screen;
        PaymentsLoading = screen.LoadAsync();
    }

    public void ShowDashboard()
    {
        if (!IsSignedIn)
        {
            return;
        }

        var screen = _createDashboard();
        CurrentView = screen;
        DashboardLoading = screen.LoadAsync();
    }

    public void ShowStaff()
    {
        if (!IsSignedIn)
        {
            return;
        }

        var screen = _createStaff();
        CurrentView = screen;
        StaffLoading = screen.LoadAsync();
    }

    public void ShowImport()
    {
        if (!IsSignedIn)
        {
            return;
        }

        CurrentView = _createImport();
    }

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

        ShowSpaRequests();
        RaiseSessionChanged();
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
        ShowSpaRequestsCommand.RaiseCanExecuteChanged();
        ShowRestaurantTablesCommand.RaiseCanExecuteChanged();
        ShowCustomersCommand.RaiseCanExecuteChanged();
        ShowReservationsCommand.RaiseCanExecuteChanged();
        ShowRoomTypesCommand.RaiseCanExecuteChanged();
        ShowRoomAvailabilityCommand.RaiseCanExecuteChanged();
        ShowPaymentsCommand.RaiseCanExecuteChanged();
        ShowDashboardCommand.RaiseCanExecuteChanged();
        ShowStaffCommand.RaiseCanExecuteChanged();
        ShowImportCommand.RaiseCanExecuteChanged();
    }
}
