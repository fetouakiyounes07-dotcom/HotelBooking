using System.Collections.ObjectModel;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Customers;
using HotelBooking.Domain.Enums;
using HotelBooking.Wpf.Mvvm;
using HotelBooking.Wpf.Session;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Wpf.ViewModels;

/// <summary>
/// Clients du back-office : consultation en lecture seule, recherche par nom ou e-mail, pagination.
/// Réservé aux Admin : un autre compte voit le message d'accès et aucun appel au service n'est fait.
/// Journaux : identifiants et numéros de page uniquement, jamais le texte recherché ni les coordonnées.
/// </summary>
public sealed class CustomersViewModel : ObservableObject
{
    public const int PageSize = 20;
    public const int SearchMaxLength = 100;

    public const string LoadErrorMessage =
        "Impossible de charger les clients (base de données injoignable). Réessayez avec « Actualiser ».";

    public const string NotAdminMessage = "Cette section est réservée aux administrateurs.";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IStaffSession _session;
    private readonly ILogger<CustomersViewModel> _logger;

    private string _searchText = string.Empty;
    private string? _errorMessage;
    private bool _isBusy;
    private int _page = 1;
    private int _totalPages;
    private int _totalCount;

    public CustomersViewModel(IServiceScopeFactory scopeFactory, IStaffSession session, ILogger<CustomersViewModel> logger)
    {
        _scopeFactory = scopeFactory;
        _session = session;
        _logger = logger;

        SearchCommand = new AsyncRelayCommand(() => LoadAsync(1), () => CanUse);
        RefreshCommand = new AsyncRelayCommand(() => LoadAsync(Page), () => CanUse);
        PreviousPageCommand = new AsyncRelayCommand(() => LoadAsync(Page - 1), () => CanUse && Page > 1);
        NextPageCommand = new AsyncRelayCommand(() => LoadAsync(Page + 1), () => CanUse && Page < TotalPages);
    }

    /// <summary>Vrai pour le compte Admin connecté, lu à chaque appel.</summary>
    public bool IsAdmin => _session.Current?.Role == UserRole.Admin;

    private bool CanUse => IsAdmin && !IsBusy;

    public bool ShowAccessDenied => !IsAdmin;

    public string? AccessMessage => ShowAccessDenied ? NotAdminMessage : null;

    public ObservableCollection<CustomerSummaryDto> Customers { get; } = new();

    public AsyncRelayCommand SearchCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand PreviousPageCommand { get; }
    public AsyncRelayCommand NextPageCommand { get; }

    public int SearchTextMaxLength => SearchMaxLength;

    public string SearchText
    {
        get => _searchText;
        set => SetProperty(ref _searchText, value ?? string.Empty);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                RaiseState();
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
                RaiseState();
            }
        }
    }

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    public int Page
    {
        get => _page;
        private set
        {
            if (SetProperty(ref _page, value))
            {
                RaiseState();
            }
        }
    }

    public int TotalPages
    {
        get => _totalPages;
        private set
        {
            if (SetProperty(ref _totalPages, value))
            {
                RaiseState();
            }
        }
    }

    public int TotalCount
    {
        get => _totalCount;
        private set
        {
            if (SetProperty(ref _totalCount, value))
            {
                RaiseState();
            }
        }
    }

    public bool ShowLoadingState => IsBusy;

    /// <summary>Message « aucun client » : seulement une fois le chargement terminé, sans erreur.</summary>
    public bool ShowEmptyState => IsAdmin && !IsBusy && !HasError && TotalCount == 0;

    public string CountLabel => !IsAdmin ? string.Empty : TotalCount switch
    {
        0 => string.IsNullOrWhiteSpace(SearchText) ? "Aucun client enregistré" : "Aucun client ne correspond à la recherche",
        1 => "1 client",
        _ => $"{TotalCount} clients"
    };

    public string PageLabel => TotalPages <= 1 ? "Page 1 sur 1" : $"Page {Page} sur {TotalPages}";

    /// <summary>
    /// Charge la page demandée, bornée à la dernière page existante. Un non-Admin ne déclenche aucun appel.
    /// </summary>
    public async Task LoadAsync(int page)
    {
        var staff = _session.Current;
        if (staff is null || staff.Role != UserRole.Admin)
        {
            Customers.Clear();
            TotalCount = 0;
            TotalPages = 0;
            Page = 1;
            ErrorMessage = null;
            return;
        }

        page = Math.Max(1, page);
        ErrorMessage = null;
        IsBusy = true;
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<ICustomerBackOffice>();
            var result = await service.SearchAsync(staff.UserId, SearchText, page, PageSize);

            // Page devenue vide (fiches supprimées entre-temps) : on revient à la dernière page existante.
            if (result.Items.Count == 0 && result.TotalCount > 0 && page > result.TotalPages)
            {
                result = await service.SearchAsync(staff.UserId, SearchText, result.TotalPages, PageSize);
            }

            Customers.Clear();
            foreach (var customer in result.Items)
            {
                Customers.Add(customer);
            }

            TotalCount = result.TotalCount;
            TotalPages = result.TotalPages;
            Page = result.Page;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec du chargement des clients (page {Page})", page);
            ErrorMessage = LoadErrorMessage;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void RaiseState()
    {
        OnPropertyChanged(nameof(HasError));
        OnPropertyChanged(nameof(ShowLoadingState));
        OnPropertyChanged(nameof(ShowEmptyState));
        OnPropertyChanged(nameof(CountLabel));
        OnPropertyChanged(nameof(PageLabel));
        SearchCommand.RaiseCanExecuteChanged();
        RefreshCommand.RaiseCanExecuteChanged();
        PreviousPageCommand.RaiseCanExecuteChanged();
        NextPageCommand.RaiseCanExecuteChanged();
    }
}
