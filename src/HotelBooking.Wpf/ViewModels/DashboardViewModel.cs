using System.Collections.ObjectModel;
using System.Globalization;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Dashboard;
using HotelBooking.Domain.Enums;
using HotelBooking.Wpf.Mvvm;
using HotelBooking.Wpf.Session;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Wpf.ViewModels;

/// <summary>Une ligne du planning des jours à venir, mise en forme pour l'affichage.</summary>
public sealed record ForecastRow(string DateLabel, string Occupied, string Blocked, string Free);

/// <summary>
/// Tableau de bord : occupation, disponibilité, arrivées et départs, réservations, soldes et alertes.
/// Réservé aux comptes Admin ; un autre compte voit un message d'accès et aucun appel n'est fait.
/// </summary>
public sealed class DashboardViewModel : ObservableObject
{
    public const string LoadErrorMessage =
        "Impossible de charger le tableau de bord (base de données injoignable). Réessayez avec « Actualiser ».";

    public const string NotAdminMessage = "Le tableau de bord est réservé aux administrateurs.";

    private static readonly CultureInfo FrenchCulture = CultureInfo.GetCultureInfo("fr-FR");

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IStaffSession _session;
    private readonly ILogger<DashboardViewModel> _logger;

    private DashboardSummaryDto? _summary;
    private string? _errorMessage;
    private bool _isBusy;

    public DashboardViewModel(
        IServiceScopeFactory scopeFactory,
        IStaffSession session,
        ILogger<DashboardViewModel> logger)
    {
        _scopeFactory = scopeFactory;
        _session = session;
        _logger = logger;

        RefreshCommand = new AsyncRelayCommand(LoadAsync, () => IsAdmin && !IsBusy);
    }

    public AsyncRelayCommand RefreshCommand { get; }

    public ObservableCollection<ForecastRow> Days { get; } = new();

    /// <summary>Vrai pour le compte Admin connecté. Lu à chaque appel.</summary>
    public bool IsAdmin => _session.Current?.Role == UserRole.Admin;

    public string? AccessMessage => IsAdmin ? null : NotAdminMessage;

    public DashboardSummaryDto? Summary => _summary;

    public string DateTitle => _summary is null
        ? "Tableau de bord"
        : $"Tableau de bord du {_summary.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}";

    public string OccupancyLabel => Format(s =>
        $"{s.OccupiedTonight} / {s.ActiveRooms} chambres occupées ({s.OccupancyRate.ToString("P0", FrenchCulture)})");

    public string FreeLabel => Format(s => $"{s.FreeTonight} chambres libres ce soir, {s.BlockedTonight} bloquées");

    public string ArrivalsLabel => Format(s => $"Arrivées aujourd'hui : {s.ArrivalsToday}");

    public string DeparturesLabel => Format(s => $"Départs aujourd'hui : {s.DeparturesToday}");

    public string NewReservationsLabel => Format(s => $"Réservations créées aujourd'hui : {s.NewReservationsToday}");

    public string OpenBalanceLabel => Format(s => $"Solde à encaisser : {PaymentsViewModel.Money(s.OpenBalance)}");

    public string CollectedTodayLabel => Format(s => $"Encaissé aujourd'hui : {PaymentsViewModel.Money(s.CollectedToday)}");

    public string AlertsLabel => Format(s =>
        $"Alertes : {s.AlertCount} (dont {s.PendingPaymentCount} paiement(s) en attente)");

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
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                RefreshCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Recharge les indicateurs. Sans effet et sans appel pour un compte non Admin.</summary>
    public async Task LoadAsync()
    {
        ErrorMessage = null;
        if (!IsAdmin)
        {
            _summary = null;
            Days.Clear();
            RaiseSummaryProperties();
            RefreshCommand.RaiseCanExecuteChanged();
            return;
        }

        IsBusy = true;
        try
        {
            var staffUserId = _session.Current!.UserId;
            await using var scope = _scopeFactory.CreateAsyncScope();
            _summary = await scope.ServiceProvider.GetRequiredService<IDashboardQueries>().GetSummaryAsync(staffUserId);

            Days.Clear();
            if (_summary is not null)
            {
                foreach (var day in _summary.NextDays)
                {
                    Days.Add(new ForecastRow(
                        day.Date.ToString("dddd dd/MM", FrenchCulture),
                        $"{day.Occupied} occupée(s)",
                        $"{day.Blocked} bloquée(s)",
                        $"{day.Free} libre(s)"));
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec du chargement du tableau de bord");
            ErrorMessage = LoadErrorMessage;
        }
        finally
        {
            IsBusy = false;
        }

        RaiseSummaryProperties();
    }

    private string Format(Func<DashboardSummaryDto, string> format)
        => _summary is null ? string.Empty : format(_summary);

    private void RaiseSummaryProperties()
    {
        OnPropertyChanged(nameof(IsAdmin));
        OnPropertyChanged(nameof(AccessMessage));
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(DateTitle));
        OnPropertyChanged(nameof(OccupancyLabel));
        OnPropertyChanged(nameof(FreeLabel));
        OnPropertyChanged(nameof(ArrivalsLabel));
        OnPropertyChanged(nameof(DeparturesLabel));
        OnPropertyChanged(nameof(NewReservationsLabel));
        OnPropertyChanged(nameof(OpenBalanceLabel));
        OnPropertyChanged(nameof(CollectedTodayLabel));
        OnPropertyChanged(nameof(AlertsLabel));
    }
}
