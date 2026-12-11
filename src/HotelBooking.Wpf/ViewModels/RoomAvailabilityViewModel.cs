using System.Collections.ObjectModel;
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
/// Chambres et disponibilités : activation, blocages (travaux) et leur suppression. Réservé aux comptes Admin :
/// un autre compte voit un message d'accès et aucun appel au service n'est fait. Une opération = une portée DI.
/// Journaux : identifiants uniquement.
/// </summary>
public sealed class RoomAvailabilityViewModel : ObservableObject
{
    public const string LoadErrorMessage =
        "Impossible de charger les chambres (base de données injoignable). Réessayez avec « Actualiser ».";

    public const string BlocksErrorMessage = "Impossible de charger les blocages de cette chambre.";

    public const string OperationErrorMessage = "L'opération n'a pas pu aboutir (erreur technique). Réessayez.";

    public const string NotAdminMessage =
        "Cette section est réservée aux administrateurs. Connectez-vous avec un compte Admin pour gérer les chambres.";

    public const string NotFoundMessage = "Cette chambre ou ce blocage n'existe plus. La liste a été actualisée.";

    public const string ReservationsOverlapMessage =
        "Des réservations occupent déjà la chambre sur cette période. Choisissez d'autres dates.";

    public const string BlockOverlapsMessage = "Un autre blocage couvre déjà une partie de cette période.";

    public const string HasUpcomingReservationsMessage =
        "Cette chambre a des réservations à venir. Annulez-les, ou attendez qu'elles soient passées, avant de la désactiver.";

    public const string BlockAlreadyEndedMessage =
        "Ce blocage est terminé : il reste dans l'historique et ne se supprime plus.";

    public const string PeriodRuleMessage = "La date de fin doit être après la date de début (au moins une nuit).";

    public const string MissingDatesMessage = "Choisissez la date de début et la date de fin.";

    public static readonly string ReasonRuleMessage =
        $"Le motif est obligatoire : de 1 à {RoomBlockRules.MaxReasonLength} caractères.";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IStaffSession _session;
    private readonly ILogger<RoomAvailabilityViewModel> _logger;

    private RoomAdminDto? _selectedRoom;
    private RoomBlockDto? _selectedBlock;
    private DateTime? _blockStart;
    private DateTime? _blockEnd;
    private string _blockReason = string.Empty;
    private string? _statusMessage;
    private string? _errorMessage;
    private bool _isBusy;

    public RoomAvailabilityViewModel(
        IServiceScopeFactory scopeFactory,
        IStaffSession session,
        ILogger<RoomAvailabilityViewModel> logger)
    {
        _scopeFactory = scopeFactory;
        _session = session;
        _logger = logger;

        RefreshCommand = new AsyncRelayCommand(RefreshAsync, () => CanManage && !IsBusy);
        AddBlockCommand = new AsyncRelayCommand(AddBlockAsync, () => CanAddBlock);
        RemoveBlockCommand = new AsyncRelayCommand(RemoveBlockAsync, () => CanManage && !IsBusy && SelectedBlock is not null);
        ToggleActiveCommand = new AsyncRelayCommand(ToggleActiveAsync, () => CanManage && !IsBusy && SelectedRoom is not null);
    }

    /// <summary>Vrai pour le compte Admin connecté. Lu à chaque appel.</summary>
    public bool IsAdmin => _session.Current?.Role == UserRole.Admin;

    public bool ShowAccessDenied => !IsAdmin;

    public string? AccessMessage => ShowAccessDenied ? NotAdminMessage : null;

    private bool CanManage => IsAdmin;

    public ObservableCollection<RoomAdminDto> Rooms { get; } = new();

    public ObservableCollection<RoomBlockDto> Blocks { get; } = new();

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand AddBlockCommand { get; }
    public AsyncRelayCommand RemoveBlockCommand { get; }
    public AsyncRelayCommand ToggleActiveCommand { get; }

    /// <summary>Demande de confirmation avant suppression d'un blocage (fournie par la vue). Par défaut : confirmé.</summary>
    public Func<string, bool> ConfirmRemove { get; set; } = _ => true;

    /// <summary>Tâche du chargement des blocages de la chambre sélectionnée (attendue par les tests).</summary>
    public Task BlocksLoading { get; private set; } = Task.CompletedTask;

    public RoomAdminDto? SelectedRoom
    {
        get => _selectedRoom;
        set
        {
            if (!SetProperty(ref _selectedRoom, value))
            {
                return;
            }

            SelectedBlock = null;
            Blocks.Clear();
            OnPropertyChanged(nameof(IsRoomSelected));
            OnPropertyChanged(nameof(FormTitle));
            OnPropertyChanged(nameof(ToggleActiveLabel));
            OnPropertyChanged(nameof(BlockListLabel));

            if (value is not null)
            {
                BlocksLoading = LoadBlocksAsync(value.Id);
            }

            RaiseCommandsCanExecuteChanged();
        }
    }

    public bool IsRoomSelected => SelectedRoom is not null;

    public string FormTitle => SelectedRoom is null ? "Choisissez une chambre" : $"Chambre {SelectedRoom.Number}";

    public string ToggleActiveLabel => SelectedRoom?.IsActive == false ? "Réactiver la chambre" : "Désactiver la chambre";

    public RoomBlockDto? SelectedBlock
    {
        get => _selectedBlock;
        set
        {
            if (SetProperty(ref _selectedBlock, value))
            {
                RaiseCommandsCanExecuteChanged();
            }
        }
    }

    public string BlockListLabel => SelectedRoom is null
        ? string.Empty
        : Blocks.Count switch
        {
            0 => "Aucun blocage à venir.",
            1 => "1 blocage à venir",
            _ => $"{Blocks.Count} blocages à venir"
        };

    public DateTime? BlockStart
    {
        get => _blockStart;
        set
        {
            if (SetProperty(ref _blockStart, value))
            {
                OnBlockFormChanged();
            }
        }
    }

    public DateTime? BlockEnd
    {
        get => _blockEnd;
        set
        {
            if (SetProperty(ref _blockEnd, value))
            {
                OnBlockFormChanged();
            }
        }
    }

    public string BlockReason
    {
        get => _blockReason;
        set
        {
            if (SetProperty(ref _blockReason, value ?? string.Empty))
            {
                OnBlockFormChanged();
            }
        }
    }

    public int ReasonMaxLength => RoomBlockRules.MaxReasonLength;

    public bool IsBlockPeriodValid => BlockStart is { } start
        && BlockEnd is { } end
        && RoomBlockRules.IsValidPeriod(DateOnly.FromDateTime(start), DateOnly.FromDateTime(end));

    public string? BlockPeriodError => IsBlockPeriodValid
        ? null
        : BlockStart is null || BlockEnd is null ? MissingDatesMessage : PeriodRuleMessage;

    public bool IsBlockReasonValid => RoomBlockRules.IsValidReason(BlockReason);

    public string? BlockReasonError => IsBlockReasonValid ? null : ReasonRuleMessage;

    public bool IsBlockFormValid => IsBlockPeriodValid && IsBlockReasonValid;

    private bool CanAddBlock => CanManage && !IsBusy && SelectedRoom is not null && IsBlockFormValid;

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

    public bool IsEmpty => Rooms.Count == 0;

    public bool ShowEmptyState => IsAdmin && IsEmpty && !IsBusy;

    public bool ShowLoadingState => IsBusy;

    public string CountLabel => Rooms.Count switch
    {
        0 => "Aucune chambre enregistrée",
        1 => "1 chambre",
        _ => $"{Rooms.Count} chambres"
    };

    /// <summary>Recharge la liste et garde la chambre sélectionnée, si elle existe encore.</summary>
    public async Task LoadAsync(int? selectRoomId = null)
    {
        if (!IsAdmin)
        {
            Rooms.Clear();
            SelectedRoom = null;
            RefreshListProperties();
            RaiseCommandsCanExecuteChanged();
            return;
        }

        IsBusy = true;
        try
        {
            var staffUserId = _session.Current!.UserId;
            await using var scope = _scopeFactory.CreateAsyncScope();
            var rooms = await scope.ServiceProvider.GetRequiredService<IRoomAvailabilityManagement>()
                .GetRoomsAsync(staffUserId);

            Rooms.Clear();
            foreach (var room in rooms)
            {
                Rooms.Add(room);
            }

            SelectedRoom = selectRoomId is null ? null : Rooms.FirstOrDefault(r => r.Id == selectRoomId);
            RefreshListProperties();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec du chargement des chambres");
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
        return LoadAsync(SelectedRoom?.Id);
    }

    private async Task AddBlockAsync()
    {
        var room = SelectedRoom;
        if (room is null || !IsBlockFormValid)
        {
            return;
        }

        var request = new RoomBlockRequest(
            DateOnly.FromDateTime(BlockStart!.Value),
            DateOnly.FromDateTime(BlockEnd!.Value),
            BlockReason);
        var staffUserId = _session.Current?.UserId ?? 0;

        await RunAsync(
            room.Id,
            service => service.AddBlockAsync(staffUserId, room.Id, request),
            $"Blocage ajouté sur la chambre {room.Number}.",
            clearBlockForm: true);
    }

    private async Task RemoveBlockAsync()
    {
        var block = SelectedBlock;
        var room = SelectedRoom;
        if (block is null || room is null || !ConfirmRemove(block.Reason))
        {
            return;
        }

        var staffUserId = _session.Current?.UserId ?? 0;
        await RunAsync(
            room.Id,
            service => service.RemoveBlockAsync(staffUserId, block.Id),
            "Blocage supprimé.",
            clearBlockForm: false);
    }

    private async Task ToggleActiveAsync()
    {
        var room = SelectedRoom;
        if (room is null)
        {
            return;
        }

        var activate = !room.IsActive;
        var staffUserId = _session.Current?.UserId ?? 0;
        await RunAsync(
            room.Id,
            service => service.SetActiveAsync(staffUserId, room.Id, activate),
            activate ? $"Chambre {room.Number} réactivée." : $"Chambre {room.Number} désactivée.",
            clearBlockForm: false);
    }

    /// <summary>
    /// Exécute une opération dans sa propre portée, affiche le résultat, puis recharge la liste en gardant la chambre.
    /// </summary>
    private async Task RunAsync(
        int roomId,
        Func<IRoomAvailabilityManagement, Task<RoomAvailabilityResult>> operation,
        string successMessage,
        bool clearBlockForm)
    {
        ClearMessages();
        if (!IsAdmin)
        {
            ErrorMessage = NotAdminMessage;
            return;
        }

        RoomAvailabilityResult? result = null;
        IsBusy = true;
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            result = await operation(scope.ServiceProvider.GetRequiredService<IRoomAvailabilityManagement>());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec technique de l'opération sur la chambre {RoomId}", roomId);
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
                "Opération sur la chambre {RoomId} non appliquée : {RoomAvailabilityError}", roomId, result.Error);
            ErrorMessage = DescribeError(result.Error);
            if (result.Error == RoomAvailabilityError.NotFound)
            {
                await LoadAsync(null);
            }

            return;
        }

        StatusMessage = successMessage;
        if (clearBlockForm)
        {
            ClearBlockForm();
        }

        await LoadAsync(roomId);
    }

    private async Task LoadBlocksAsync(int roomId)
    {
        if (!IsAdmin)
        {
            return;
        }

        try
        {
            var staffUserId = _session.Current!.UserId;
            await using var scope = _scopeFactory.CreateAsyncScope();
            var blocks = await scope.ServiceProvider.GetRequiredService<IRoomAvailabilityManagement>()
                .GetBlocksAsync(staffUserId, roomId);

            // La sélection a pu changer pendant le chargement : on ignore alors ce résultat.
            if (SelectedRoom?.Id == roomId)
            {
                Blocks.Clear();
                foreach (var block in blocks)
                {
                    Blocks.Add(block);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec du chargement des blocages de la chambre {RoomId}", roomId);
            if (SelectedRoom?.Id == roomId)
            {
                ErrorMessage = BlocksErrorMessage;
            }
        }

        OnPropertyChanged(nameof(BlockListLabel));
    }

    private void ClearBlockForm()
    {
        BlockStart = null;
        BlockEnd = null;
        BlockReason = string.Empty;
    }

    private static string DescribeError(RoomAvailabilityError? error) => error switch
    {
        RoomAvailabilityError.NotFound => NotFoundMessage,
        RoomAvailabilityError.InvalidPeriod => PeriodRuleMessage,
        RoomAvailabilityError.InvalidReason => ReasonRuleMessage,
        RoomAvailabilityError.ReservationsOverlap => ReservationsOverlapMessage,
        RoomAvailabilityError.BlockOverlaps => BlockOverlapsMessage,
        RoomAvailabilityError.HasUpcomingReservations => HasUpcomingReservationsMessage,
        RoomAvailabilityError.BlockAlreadyEnded => BlockAlreadyEndedMessage,
        RoomAvailabilityError.NotAuthorized => NotAdminMessage,
        _ => OperationErrorMessage
    };

    private void OnBlockFormChanged()
    {
        OnPropertyChanged(nameof(IsBlockPeriodValid));
        OnPropertyChanged(nameof(BlockPeriodError));
        OnPropertyChanged(nameof(BlockReasonError));
        OnPropertyChanged(nameof(IsBlockFormValid));
        AddBlockCommand.RaiseCanExecuteChanged();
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
        OnPropertyChanged(nameof(ToggleActiveLabel));
        RefreshCommand.RaiseCanExecuteChanged();
        AddBlockCommand.RaiseCanExecuteChanged();
        RemoveBlockCommand.RaiseCanExecuteChanged();
        ToggleActiveCommand.RaiseCanExecuteChanged();
    }
}
