using System.Collections.ObjectModel;
using System.Globalization;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Wpf.Mvvm;
using HotelBooking.Wpf.Session;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Wpf.ViewModels;

/// <summary>
/// Types de chambre et tarifs : liste, création et modification. Réservé aux comptes Admin : un autre compte voit
/// un message d'accès et aucun appel au service n'est fait. Une opération = une portée DI (DbContext neuf).
/// Journaux : identifiants uniquement.
/// </summary>
public sealed class RoomTypesViewModel : ObservableObject
{
    public const string LoadErrorMessage =
        "Impossible de charger les types de chambre (base de données injoignable). Réessayez avec « Actualiser ».";

    public const string OperationErrorMessage = "L'opération n'a pas pu aboutir (erreur technique). Réessayez.";

    public const string NotAdminMessage =
        "Cette section est réservée aux administrateurs. Connectez-vous avec un compte Admin pour gérer les types de chambre.";

    public const string NotFoundMessage = "Ce type de chambre n'existe plus. Actualisez la liste.";

    public const string NameAlreadyUsedMessage = "Un autre type de chambre porte déjà ce nom.";

    public const string PriceNoteMessage =
        "Modifier le tarif ne change pas les réservations déjà enregistrées : elles gardent le tarif de leur création.";

    public static readonly string NameRuleMessage =
        $"Le nom doit comporter de 1 à {RoomTypeRules.MaxNameLength} caractères.";

    public static readonly string CapacityRuleMessage =
        $"La capacité doit être comprise entre {RoomTypeRules.MinCapacity} et {RoomTypeRules.MaxCapacity} personnes.";

    public static readonly string PriceRuleMessage =
        "Le tarif par nuit doit être supérieur à 0 €, ne pas dépasser 10 000 €, et avoir au plus deux décimales.";

    public static readonly string DescriptionRuleMessage =
        $"La description ne peut pas dépasser {RoomTypeRules.MaxDescriptionLength} caractères.";

    private static readonly CultureInfo FrenchCulture = CultureInfo.GetCultureInfo("fr-FR");

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IStaffSession _session;
    private readonly ILogger<RoomTypesViewModel> _logger;

    private RoomTypeAdminDto? _selectedRoomType;
    private string _name = string.Empty;
    private string _capacityText = string.Empty;
    private string _priceText = string.Empty;
    private string _description = string.Empty;
    private string? _statusMessage;
    private string? _errorMessage;
    private bool _isBusy;

    public RoomTypesViewModel(
        IServiceScopeFactory scopeFactory,
        IStaffSession session,
        ILogger<RoomTypesViewModel> logger)
    {
        _scopeFactory = scopeFactory;
        _session = session;
        _logger = logger;

        RefreshCommand = new AsyncRelayCommand(RefreshAsync, () => CanManage && !IsBusy);
        NewCommand = new RelayCommand(StartNew, () => CanManage && !IsBusy);
        SaveCommand = new AsyncRelayCommand(SaveAsync, () => CanManage && !IsBusy && IsFormValid);
    }

    /// <summary>Vrai pour le compte Admin connecté. Lu à chaque appel : une session sans Admin ne gère rien.</summary>
    public bool IsAdmin => _session.Current?.Role == UserRole.Admin;

    /// <summary>Vrai si l'écran doit afficher le message d'accès réservé.</summary>
    public bool ShowAccessDenied => !IsAdmin;

    public string? AccessMessage => ShowAccessDenied ? NotAdminMessage : null;

    private bool CanManage => IsAdmin;

    public ObservableCollection<RoomTypeAdminDto> RoomTypes { get; } = new();

    public AsyncRelayCommand RefreshCommand { get; }
    public RelayCommand NewCommand { get; }
    public AsyncRelayCommand SaveCommand { get; }

    public RoomTypeAdminDto? SelectedRoomType
    {
        get => _selectedRoomType;
        set
        {
            if (!SetProperty(ref _selectedRoomType, value))
            {
                return;
            }

            if (value is not null)
            {
                Name = value.Name;
                CapacityText = value.Capacity.ToString(CultureInfo.InvariantCulture);
                PriceText = value.PricePerNight.ToString("0.00", FrenchCulture);
                Description = value.Description ?? string.Empty;
            }

            OnPropertyChanged(nameof(IsEditing));
            OnPropertyChanged(nameof(FormTitle));
            RaiseCommandsCanExecuteChanged();
        }
    }

    public bool IsEditing => SelectedRoomType is not null;

    public string FormTitle => SelectedRoomType is null ? "Nouveau type de chambre" : $"Type {SelectedRoomType.Name}";

    public int NameMaxLength => RoomTypeRules.MaxNameLength;

    public int DescriptionMaxLength => RoomTypeRules.MaxDescriptionLength;

    public string Name
    {
        get => _name;
        set
        {
            if (SetProperty(ref _name, value ?? string.Empty))
            {
                OnFormChanged();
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
                OnFormChanged();
            }
        }
    }

    /// <summary>Tarif saisi, avec une virgule ou un point décimal.</summary>
    public string PriceText
    {
        get => _priceText;
        set
        {
            if (SetProperty(ref _priceText, value ?? string.Empty))
            {
                OnFormChanged();
            }
        }
    }

    public string Description
    {
        get => _description;
        set
        {
            if (SetProperty(ref _description, value ?? string.Empty))
            {
                OnFormChanged();
            }
        }
    }

    public bool IsNameValid => RoomTypeRules.IsValidName(Name);

    public bool IsCapacityValid => TryReadCapacity(out _);

    public bool IsPriceValid => TryReadPrice(out _);

    public bool IsDescriptionValid => RoomTypeRules.IsValidDescription(Description);

    public bool IsFormValid => IsNameValid && IsCapacityValid && IsPriceValid && IsDescriptionValid;

    public string? NameError => IsNameValid ? null : NameRuleMessage;

    public string? CapacityError => IsCapacityValid ? null : CapacityRuleMessage;

    public string? PriceError => IsPriceValid ? null : PriceRuleMessage;

    public string? DescriptionError => IsDescriptionValid ? null : DescriptionRuleMessage;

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

    public bool IsEmpty => RoomTypes.Count == 0;

    /// <summary>Message « aucun type » : seulement pour un Admin, une fois le chargement terminé.</summary>
    public bool ShowEmptyState => IsAdmin && IsEmpty && !IsBusy;

    /// <summary>Message de chargement : pendant tout appel au service.</summary>
    public bool ShowLoadingState => IsBusy;

    public string CountLabel => RoomTypes.Count switch
    {
        0 => "Aucun type de chambre enregistré",
        1 => "1 type de chambre",
        _ => $"{RoomTypes.Count} types de chambre"
    };

    /// <summary>Recharge la liste et garde le type sélectionné, s'il existe encore.</summary>
    public async Task LoadAsync(int? selectRoomTypeId = null)
    {
        if (!IsAdmin)
        {
            RoomTypes.Clear();
            SelectedRoomType = null;
            RefreshListProperties();
            RaiseCommandsCanExecuteChanged();
            return;
        }

        IsBusy = true;
        try
        {
            var staffUserId = _session.Current!.UserId;
            await using var scope = _scopeFactory.CreateAsyncScope();
            var roomTypes = await scope.ServiceProvider.GetRequiredService<IRoomTypeManagement>()
                .GetRoomTypesAsync(staffUserId);

            RoomTypes.Clear();
            foreach (var roomType in roomTypes)
            {
                RoomTypes.Add(roomType);
            }

            SelectedRoomType = selectRoomTypeId is null ? null : RoomTypes.FirstOrDefault(t => t.Id == selectRoomTypeId);
            RefreshListProperties();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec du chargement des types de chambre");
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
        return LoadAsync(SelectedRoomType?.Id);
    }

    private void StartNew()
    {
        ClearMessages();
        SelectedRoomType = null;
        Name = string.Empty;
        CapacityText = string.Empty;
        PriceText = string.Empty;
        Description = string.Empty;
    }

    private async Task SaveAsync()
    {
        if (!IsFormValid)
        {
            return;
        }

        TryReadCapacity(out var capacity);
        TryReadPrice(out var price);
        var request = new RoomTypeRequest(RoomTypeRules.NormalizeName(Name), capacity, price, Description);
        var editingId = SelectedRoomType?.Id;
        var staffUserId = _session.Current?.UserId ?? 0;

        await RunAsync(
            editingId,
            service => editingId is null
                ? service.CreateAsync(staffUserId, request)
                : service.UpdateAsync(staffUserId, editingId.Value, request),
            result => editingId is null
                ? $"Type « {result.RoomType?.Name} » créé."
                : $"Type « {result.RoomType?.Name} » modifié.",
            result => result.RoomType?.Id);
    }

    /// <summary>
    /// Exécute une opération dans sa propre portée, affiche le résultat, puis recharge la liste.
    /// nextSelection indique le type à sélectionner après coup (null : aucun).
    /// </summary>
    private async Task RunAsync(
        int? roomTypeId,
        Func<IRoomTypeManagement, Task<RoomTypeResult>> operation,
        Func<RoomTypeResult, string> describeSuccess,
        Func<RoomTypeResult, int?> nextSelection)
    {
        ClearMessages();
        if (!IsAdmin)
        {
            ErrorMessage = NotAdminMessage;
            return;
        }

        RoomTypeResult? result = null;
        IsBusy = true;
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            result = await operation(scope.ServiceProvider.GetRequiredService<IRoomTypeManagement>());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec technique de l'opération sur le type de chambre {RoomTypeId}", roomTypeId);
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
                "Opération sur le type de chambre {RoomTypeId} non appliquée : {RoomTypeError}",
                roomTypeId, result.Error);
            ErrorMessage = DescribeError(result.Error);
            if (result.Error == RoomTypeError.NotFound)
            {
                await LoadAsync(null);
            }

            return;
        }

        StatusMessage = describeSuccess(result);
        await LoadAsync(nextSelection(result));
    }

    private bool TryReadCapacity(out int capacity)
    {
        if (int.TryParse(CapacityText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out capacity)
            && RoomTypeRules.IsValidCapacity(capacity))
        {
            return true;
        }

        capacity = 0;
        return false;
    }

    /// <summary>Accepte « 129,50 » comme « 129.50 ». Pas de séparateur de milliers.</summary>
    private bool TryReadPrice(out decimal price)
    {
        var text = PriceText.Trim().Replace(',', '.');
        if (decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out price)
            && RoomTypeRules.IsValidPrice(price))
        {
            return true;
        }

        price = 0m;
        return false;
    }

    private static string DescribeError(RoomTypeError? error) => error switch
    {
        RoomTypeError.NotFound => NotFoundMessage,
        RoomTypeError.InvalidName => NameRuleMessage,
        RoomTypeError.InvalidCapacity => CapacityRuleMessage,
        RoomTypeError.InvalidPrice => PriceRuleMessage,
        RoomTypeError.InvalidDescription => DescriptionRuleMessage,
        RoomTypeError.NameAlreadyUsed => NameAlreadyUsedMessage,
        RoomTypeError.NotAuthorized => NotAdminMessage,
        _ => OperationErrorMessage
    };

    private void OnFormChanged()
    {
        OnPropertyChanged(nameof(NameError));
        OnPropertyChanged(nameof(CapacityError));
        OnPropertyChanged(nameof(PriceError));
        OnPropertyChanged(nameof(DescriptionError));
        OnPropertyChanged(nameof(IsFormValid));
        SaveCommand.RaiseCanExecuteChanged();
    }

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
    }
}
