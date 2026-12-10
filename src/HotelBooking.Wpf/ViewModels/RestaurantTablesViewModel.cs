using System.Collections.ObjectModel;
using System.Globalization;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Restaurant;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Wpf.Mvvm;
using HotelBooking.Wpf.Session;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Wpf.ViewModels;

/// <summary>
/// Tables du restaurant : liste, création, modification, désactivation, suppression et réservations à venir.
/// Réservé aux comptes Admin : un autre compte voit un message d'accès et aucun appel au service n'est fait.
/// Une opération = une portée DI (DbContext neuf). Journaux : identifiants uniquement, jamais le nom des clients.
/// </summary>
public sealed class RestaurantTablesViewModel : ObservableObject
{
    public const string LoadErrorMessage =
        "Impossible de charger les tables du restaurant (base de données injoignable). Réessayez avec « Actualiser ».";

    public const string OperationErrorMessage = "L'opération n'a pas pu aboutir (erreur technique). Réessayez.";

    public const string NotAdminMessage =
        "Cette section est réservée aux administrateurs. Connectez-vous avec un compte Admin pour gérer les tables du restaurant.";

    public const string BookingsErrorMessage = "Impossible de charger les réservations à venir de cette table.";

    public const string NotFoundMessage = "Cette table n'existe plus. Elle a été retirée de la liste.";

    public const string NameAlreadyUsedMessage = "Une autre table porte déjà ce nom.";

    public const string CapacityBelowUpcomingPartyMessage =
        "Une réservation à venir compte plus de personnes que cette capacité. Déplacez-la ou annulez-la d'abord.";

    public const string HasUpcomingBookingsMessage =
        "Cette table a des réservations à venir. Annulez-les, ou attendez qu'elles soient passées, avant de la désactiver.";

    public const string HasBookingsMessage =
        "Cette table a déjà reçu des réservations : elle ne peut pas être supprimée. Désactivez-la à la place.";

    public static readonly string NameRuleMessage =
        $"Le nom doit comporter de 1 à {RestaurantRules.MaxTableNameLength} caractères.";

    public static readonly string CapacityRuleMessage =
        $"La capacité doit être comprise entre {RestaurantRules.MinTableCapacity} et {RestaurantRules.MaxTableCapacity} couverts.";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IStaffSession _session;
    private readonly ILogger<RestaurantTablesViewModel> _logger;

    private RestaurantTableDto? _selectedTable;
    private string _tableName = string.Empty;
    private string _capacityText = string.Empty;
    private string? _statusMessage;
    private string? _errorMessage;
    private bool _isBusy;

    public RestaurantTablesViewModel(
        IServiceScopeFactory scopeFactory,
        IStaffSession session,
        ILogger<RestaurantTablesViewModel> logger)
    {
        _scopeFactory = scopeFactory;
        _session = session;
        _logger = logger;

        RefreshCommand = new AsyncRelayCommand(RefreshAsync, () => CanManage && !IsBusy);
        NewCommand = new RelayCommand(StartNew, () => CanManage && !IsBusy);
        SaveCommand = new AsyncRelayCommand(SaveAsync, () => CanManage && !IsBusy && IsFormValid);
        ToggleActiveCommand = new AsyncRelayCommand(ToggleActiveAsync, () => CanManage && !IsBusy && SelectedTable is not null);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => CanManage && !IsBusy && SelectedTable is not null);
    }

    /// <summary>Vrai pour le compte Admin connecté. Lu à chaque appel : une session sans Admin ne gère rien.</summary>
    public bool IsAdmin => _session.Current?.Role == UserRole.Admin;

    /// <summary>Vrai si l'écran doit afficher le message d'accès réservé.</summary>
    public bool ShowAccessDenied => !IsAdmin;

    public string? AccessMessage => ShowAccessDenied ? NotAdminMessage : null;

    private bool CanManage => IsAdmin;

    public ObservableCollection<RestaurantTableDto> Tables { get; } = new();

    public ObservableCollection<RestaurantTableBookingDto> UpcomingBookings { get; } = new();

    public AsyncRelayCommand RefreshCommand { get; }
    public RelayCommand NewCommand { get; }
    public AsyncRelayCommand SaveCommand { get; }
    public AsyncRelayCommand ToggleActiveCommand { get; }
    public AsyncRelayCommand DeleteCommand { get; }

    /// <summary>Demande de confirmation avant suppression (dialogue fourni par la vue). Par défaut : confirmé.</summary>
    public Func<string, bool> ConfirmDelete { get; set; } = _ => true;

    /// <summary>Tâche du chargement des réservations à venir de la table sélectionnée (attendue par les tests).</summary>
    public Task BookingsLoading { get; private set; } = Task.CompletedTask;

    public RestaurantTableDto? SelectedTable
    {
        get => _selectedTable;
        set
        {
            if (!SetProperty(ref _selectedTable, value))
            {
                return;
            }

            OnPropertyChanged(nameof(IsEditing));
            OnPropertyChanged(nameof(FormTitle));
            OnPropertyChanged(nameof(ToggleActiveLabel));

            if (value is null)
            {
                UpcomingBookings.Clear();
            }
            else
            {
                TableName = value.Name;
                CapacityText = value.Capacity.ToString(CultureInfo.InvariantCulture);
                UpcomingBookings.Clear();
                BookingsLoading = LoadUpcomingBookingsAsync(value.Id);
            }

            OnPropertyChanged(nameof(UpcomingBookingsLabel));
            RaiseCommandsCanExecuteChanged();
        }
    }

    public bool IsEditing => SelectedTable is not null;

    public string FormTitle => SelectedTable is null ? "Nouvelle table" : $"Table {SelectedTable.Name}";

    public string ToggleActiveLabel => SelectedTable?.IsActive == false ? "Réactiver" : "Désactiver";

    public int NameMaxLength => RestaurantRules.MaxTableNameLength;

    public string TableName
    {
        get => _tableName;
        set
        {
            if (SetProperty(ref _tableName, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(NameError));
                OnPropertyChanged(nameof(IsFormValid));
                SaveCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string CapacityText
    {
        get => _capacityText;
        set
        {
            if (SetProperty(ref _capacityText, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(CapacityError));
                OnPropertyChanged(nameof(IsFormValid));
                SaveCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsNameValid => RestaurantRules.IsValidTableName(TableName);

    public bool IsCapacityValid => TryReadCapacity(out _);

    public bool IsFormValid => IsNameValid && IsCapacityValid;

    public string? NameError => IsNameValid ? null : NameRuleMessage;

    public string? CapacityError => IsCapacityValid ? null : CapacityRuleMessage;

    public string? StatusMessage
    {
        get => _statusMessage;
        private set
        {
            if (SetProperty(ref _statusMessage, value))
            {
                OnPropertyChanged(nameof(HasStatus));
            }
        }
    }

    public bool HasStatus => !string.IsNullOrEmpty(StatusMessage);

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
                OnPropertyChanged(nameof(ShowEmptyState));
                OnPropertyChanged(nameof(ShowLoadingState));
                RaiseCommandsCanExecuteChanged();
            }
        }
    }

    public bool IsEmpty => Tables.Count == 0;

    /// <summary>Message « aucune table » : seulement pour un Admin, une fois le chargement terminé.</summary>
    public bool ShowEmptyState => IsAdmin && IsEmpty && !IsBusy;

    /// <summary>Message de chargement : pendant tout appel au service.</summary>
    public bool ShowLoadingState => IsBusy;

    public string CountLabel => Tables.Count switch
    {
        0 => "Aucune table enregistrée",
        1 => "1 table",
        _ => $"{Tables.Count} tables"
    };

    public string UpcomingBookingsLabel => SelectedTable is null
        ? string.Empty
        : UpcomingBookings.Count switch
        {
            0 => "Aucune réservation à venir.",
            1 => "1 réservation à venir",
            _ => $"{UpcomingBookings.Count} réservations à venir"
        };

    /// <summary>Recharge la liste et garde la table sélectionnée, si elle existe encore.</summary>
    public async Task LoadAsync(int? selectTableId = null)
    {
        if (!IsAdmin)
        {
            Tables.Clear();
            UpcomingBookings.Clear();
            SelectedTable = null;
            RefreshListProperties();
            RaiseCommandsCanExecuteChanged();
            return;
        }

        IsBusy = true;
        try
        {
            var staffUserId = _session.Current!.UserId;
            await using var scope = _scopeFactory.CreateAsyncScope();
            var tables = await scope.ServiceProvider.GetRequiredService<IRestaurantTableManagement>()
                .GetTablesAsync(staffUserId);

            Tables.Clear();
            foreach (var table in tables)
            {
                Tables.Add(table);
            }

            SelectedTable = selectTableId is null ? null : Tables.FirstOrDefault(t => t.Id == selectTableId);
            RefreshListProperties();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec du chargement des tables du restaurant");
            ErrorMessage = LoadErrorMessage;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private Task RefreshAsync()
    {
        ClearMessages();
        return LoadAsync(SelectedTable?.Id);
    }

    private void StartNew()
    {
        ClearMessages();
        SelectedTable = null;
        TableName = string.Empty;
        CapacityText = string.Empty;
    }

    private async Task SaveAsync()
    {
        if (!IsFormValid)
        {
            return;
        }

        TryReadCapacity(out var capacity);
        var request = new RestaurantTableRequest(RestaurantRules.NormalizeTableName(TableName), capacity);
        var editingId = SelectedTable?.Id;
        var staffUserId = _session.Current?.UserId ?? 0;

        await RunAsync(
            editingId,
            service => editingId is null
                ? service.CreateAsync(staffUserId, request)
                : service.UpdateAsync(staffUserId, editingId.Value, request),
            result => editingId is null
                ? $"Table {result.Table?.Name} créée."
                : $"Table {result.Table?.Name} modifiée.",
            result => result.Table?.Id);
    }

    private async Task ToggleActiveAsync()
    {
        var table = SelectedTable;
        if (table is null)
        {
            return;
        }

        var activate = !table.IsActive;
        var staffUserId = _session.Current?.UserId ?? 0;
        await RunAsync(
            table.Id,
            service => service.SetActiveAsync(staffUserId, table.Id, activate),
            _ => activate ? $"Table {table.Name} réactivée." : $"Table {table.Name} désactivée.",
            _ => table.Id);
    }

    private async Task DeleteAsync()
    {
        var table = SelectedTable;
        if (table is null || !ConfirmDelete(table.Name))
        {
            return;
        }

        var staffUserId = _session.Current?.UserId ?? 0;
        await RunAsync(
            table.Id,
            service => service.DeleteAsync(staffUserId, table.Id),
            _ => $"Table {table.Name} supprimée.",
            _ => null);
    }

    /// <summary>
    /// Exécute une opération dans sa propre portée, affiche le résultat, puis recharge la liste.
    /// nextSelection indique la table à sélectionner après coup (null : aucune).
    /// </summary>
    private async Task RunAsync(
        int? tableId,
        Func<IRestaurantTableManagement, Task<RestaurantTableResult>> operation,
        Func<RestaurantTableResult, string> describeSuccess,
        Func<RestaurantTableResult, int?> nextSelection)
    {
        ClearMessages();
        if (!IsAdmin)
        {
            ErrorMessage = NotAdminMessage;
            return;
        }

        RestaurantTableResult? result = null;
        IsBusy = true;
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            result = await operation(scope.ServiceProvider.GetRequiredService<IRestaurantTableManagement>());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec technique de l'opération sur la table {RestaurantTableId}", tableId);
            ErrorMessage = OperationErrorMessage;
        }
        finally
        {
            IsBusy = false;
        }

        if (result is null)
        {
            return;
        }

        if (!result.Succeeded)
        {
            _logger.LogInformation(
                "Opération sur la table {RestaurantTableId} non appliquée : {RestaurantTableError}",
                tableId, result.Error);
            ErrorMessage = DescribeError(result.Error);
            if (result.Error == RestaurantTableError.NotFound)
            {
                await LoadAsync(null);
            }

            return;
        }

        StatusMessage = describeSuccess(result);
        await LoadAsync(nextSelection(result));
    }

    private async Task LoadUpcomingBookingsAsync(int tableId)
    {
        if (!IsAdmin)
        {
            return;
        }

        try
        {
            var staffUserId = _session.Current!.UserId;
            await using var scope = _scopeFactory.CreateAsyncScope();
            var bookings = await scope.ServiceProvider.GetRequiredService<IRestaurantTableManagement>()
                .GetUpcomingBookingsAsync(staffUserId, tableId);

            // La sélection a pu changer pendant le chargement : on ignore alors ce résultat.
            if (SelectedTable?.Id == tableId)
            {
                UpcomingBookings.Clear();
                foreach (var booking in bookings)
                {
                    UpcomingBookings.Add(booking);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec du chargement des réservations à venir de la table {RestaurantTableId}", tableId);
            if (SelectedTable?.Id == tableId)
            {
                ErrorMessage = BookingsErrorMessage;
            }
        }

        OnPropertyChanged(nameof(UpcomingBookingsLabel));
    }

    private bool TryReadCapacity(out int capacity)
    {
        if (int.TryParse(CapacityText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out capacity)
            && RestaurantRules.IsValidTableCapacity(capacity))
        {
            return true;
        }

        capacity = 0;
        return false;
    }

    private static string DescribeError(RestaurantTableError? error) => error switch
    {
        RestaurantTableError.NotFound => NotFoundMessage,
        RestaurantTableError.InvalidName => NameRuleMessage,
        RestaurantTableError.InvalidCapacity => CapacityRuleMessage,
        RestaurantTableError.NameAlreadyUsed => NameAlreadyUsedMessage,
        RestaurantTableError.CapacityBelowUpcomingParty => CapacityBelowUpcomingPartyMessage,
        RestaurantTableError.HasUpcomingBookings => HasUpcomingBookingsMessage,
        RestaurantTableError.HasBookings => HasBookingsMessage,
        RestaurantTableError.NotAuthorized => NotAdminMessage,
        _ => OperationErrorMessage
    };

    private void ClearMessages()
    {
        StatusMessage = null;
        ErrorMessage = null;
    }

    private void RefreshListProperties()
    {
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(ShowEmptyState));
        OnPropertyChanged(nameof(CountLabel));
    }

    private void RaiseCommandsCanExecuteChanged()
    {
        OnPropertyChanged(nameof(IsAdmin));
        OnPropertyChanged(nameof(ShowAccessDenied));
        OnPropertyChanged(nameof(AccessMessage));
        RefreshCommand.RaiseCanExecuteChanged();
        NewCommand.RaiseCanExecuteChanged();
        SaveCommand.RaiseCanExecuteChanged();
        ToggleActiveCommand.RaiseCanExecuteChanged();
        DeleteCommand.RaiseCanExecuteChanged();
    }
}
