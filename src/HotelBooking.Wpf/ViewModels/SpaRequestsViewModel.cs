using System.Collections.ObjectModel;
using System.Globalization;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Spa;
using HotelBooking.Domain.Rules;
using HotelBooking.Wpf.Mvvm;
using HotelBooking.Wpf.Session;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Wpf.ViewModels;

/// <summary>
/// Demandes de soins en attente : liste paginée côté serveur (date puis heure), confirmation ou refus
/// par le membre du personnel connecté. Une opération = une portée DI (DbContext neuf).
/// Journaux : identifiants uniquement, jamais le nom du client, les précisions ni le motif de refus.
/// </summary>
public sealed class SpaRequestsViewModel : ObservableObject
{
    public const int PageSize = 20;

    public const string LoadErrorMessage =
        "Impossible de charger les demandes de soins (base de données injoignable). Réessayez avec « Actualiser ».";

    public const string DecisionErrorMessage =
        "La décision n'a pas pu être enregistrée (erreur technique). Réessayez.";

    public const string NotSignedInMessage = "Session expirée : reconnectez-vous.";

    public static readonly string ReasonTooLongMessage =
        $"Le motif du refus ne doit pas dépasser {SpaRequestStatusRules.MaxDeclineReasonLength} caractères.";

    public const string RequestNotFoundMessage =
        "Cette demande n'existe plus. Elle a été retirée de la liste.";

    public const string AlreadyDecidedMessage =
        "Cette demande n'est plus en attente : elle a déjà été traitée par un collègue ou annulée par le client. " +
        "Elle a été retirée de la liste.";

    public const string StaffNotAllowedMessage =
        "Votre compte n'est plus autorisé à traiter les demandes (compte désactivé ou rôle modifié). " +
        "Déconnectez-vous et contactez un administrateur.";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IStaffSession _session;
    private readonly ILogger<SpaRequestsViewModel> _logger;

    private PendingSpaRequestDto? _selectedRequest;
    private string _declineReason = string.Empty;
    private string? _statusMessage;
    private string? _errorMessage;
    private bool _isBusy;
    private int _page = 1;
    private int _totalPages;
    private int _totalCount;

    public SpaRequestsViewModel(
        IServiceScopeFactory scopeFactory,
        IStaffSession session,
        ILogger<SpaRequestsViewModel> logger)
    {
        _scopeFactory = scopeFactory;
        _session = session;
        _logger = logger;

        RefreshCommand = new AsyncRelayCommand(() => LoadWithClearedMessagesAsync(Page), () => !IsBusy);
        PreviousPageCommand = new AsyncRelayCommand(() => LoadWithClearedMessagesAsync(Page - 1), () => !IsBusy && Page > 1);
        NextPageCommand = new AsyncRelayCommand(() => LoadWithClearedMessagesAsync(Page + 1), () => !IsBusy && Page < TotalPages);
        ConfirmCommand = new AsyncRelayCommand(() => DecideAsync(confirm: true), () => !IsBusy && SelectedRequest is not null);
        DeclineCommand = new AsyncRelayCommand(
            () => DecideAsync(confirm: false),
            () => !IsBusy && SelectedRequest is not null && IsDeclineReasonValid);
    }

    public ObservableCollection<PendingSpaRequestDto> Requests { get; } = new();

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand PreviousPageCommand { get; }
    public AsyncRelayCommand NextPageCommand { get; }
    public AsyncRelayCommand ConfirmCommand { get; }
    public AsyncRelayCommand DeclineCommand { get; }

    public PendingSpaRequestDto? SelectedRequest
    {
        get => _selectedRequest;
        set
        {
            if (SetProperty(ref _selectedRequest, value))
            {
                OnPropertyChanged(nameof(HasSelection));
                RaiseCommandsCanExecuteChanged();
            }
        }
    }

    public bool HasSelection => SelectedRequest is not null;

    public int DeclineReasonMaxLength => SpaRequestStatusRules.MaxDeclineReasonLength;

    /// <summary>Motif de refus facultatif, communiqué au client par e-mail. Jamais journalisé.</summary>
    public string DeclineReason
    {
        get => _declineReason;
        set
        {
            if (SetProperty(ref _declineReason, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(DeclineReasonLength));
                OnPropertyChanged(nameof(IsDeclineReasonValid));
                OnPropertyChanged(nameof(DeclineReasonError));
                DeclineCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Longueur du motif tel qu'il sera enregistré (espaces de début et de fin retirés).</summary>
    public int DeclineReasonLength => SpaRequestStatusRules.NormalizeDeclineReason(DeclineReason)?.Length ?? 0;

    public bool IsDeclineReasonValid
        => SpaRequestStatusRules.IsValidDeclineReason(SpaRequestStatusRules.NormalizeDeclineReason(DeclineReason));

    public string? DeclineReasonError => IsDeclineReasonValid ? null : ReasonTooLongMessage;

    /// <summary>Confirmation de la dernière décision.</summary>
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

    public int Page
    {
        get => _page;
        private set
        {
            if (SetProperty(ref _page, value))
            {
                OnPropertyChanged(nameof(PageLabel));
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
                OnPropertyChanged(nameof(PageLabel));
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
                OnPropertyChanged(nameof(IsEmpty));
                OnPropertyChanged(nameof(ShowEmptyState));
                OnPropertyChanged(nameof(CountLabel));
            }
        }
    }

    public bool IsEmpty => TotalCount == 0;

    /// <summary>Message « aucune demande » : seulement une fois le chargement terminé.</summary>
    public bool ShowEmptyState => IsEmpty && !IsBusy;

    /// <summary>Message de chargement : pendant tout appel au service.</summary>
    public bool ShowLoadingState => IsBusy;

    public string PageLabel => TotalPages <= 1 ? "Page 1 sur 1" : $"Page {Page} sur {TotalPages}";

    public string CountLabel => TotalCount switch
    {
        0 => "Aucune demande en attente",
        1 => "1 demande en attente",
        _ => $"{TotalCount} demandes en attente"
    };

    /// <summary>Charge la page demandée (bornée à la dernière page existante). Conserve les messages affichés.</summary>
    public async Task LoadAsync(int page)
    {
        page = Math.Max(1, page);
        IsBusy = true;
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<ISpaBookingRequestRepository>();
            var result = await repository.GetPendingAsync(page, PageSize);

            // Page devenue vide (demandes traitées entre-temps) : on revient à la dernière page existante.
            if (result.Items.Count == 0 && result.TotalCount > 0 && page > result.TotalPages)
            {
                result = await repository.GetPendingAsync(result.TotalPages, PageSize);
            }

            Requests.Clear();
            foreach (var item in result.Items)
            {
                Requests.Add(item);
            }

            SelectedRequest = null;
            TotalCount = result.TotalCount;
            TotalPages = result.TotalPages;
            Page = result.Page;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec du chargement des demandes de soin en attente (page {Page})", page);
            ErrorMessage = LoadErrorMessage;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private Task LoadWithClearedMessagesAsync(int page)
    {
        StatusMessage = null;
        ErrorMessage = null;
        return LoadAsync(page);
    }

    private async Task DecideAsync(bool confirm)
    {
        var request = SelectedRequest;
        if (request is null)
        {
            return;
        }

        StatusMessage = null;
        ErrorMessage = null;

        var staff = _session.Current;
        if (staff is null)
        {
            ErrorMessage = NotSignedInMessage;
            return;
        }

        string? reason = null;
        if (!confirm)
        {
            reason = SpaRequestStatusRules.NormalizeDeclineReason(DeclineReason);
            if (!SpaRequestStatusRules.IsValidDeclineReason(reason))
            {
                ErrorMessage = ReasonTooLongMessage;
                return;
            }
        }

        var removed = false;
        IsBusy = true;
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var decisions = scope.ServiceProvider.GetRequiredService<ISpaRequestDecisionService>();
            var result = confirm
                ? await decisions.ConfirmAsync(request.Id, staff.UserId)
                : await decisions.DeclineAsync(request.Id, staff.UserId, reason);

            if (result.Succeeded)
            {
                RemoveFromList(request);
                removed = true;
                DeclineReason = string.Empty;
                StatusMessage = DescribeSuccess(request, confirm);
            }
            else
            {
                _logger.LogInformation(
                    "Décision {Decision} sur la demande de soin {SpaBookingRequestId} non appliquée par le compte {UserId} : {Error}",
                    confirm ? "confirmation" : "refus", request.Id, staff.UserId, result.Error);

                removed = ShowDecisionError(request, result.Error);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Échec technique de la décision sur la demande de soin {SpaBookingRequestId} par le compte {UserId}",
                request.Id, staff.UserId);
            ErrorMessage = DecisionErrorMessage;
        }
        finally
        {
            IsBusy = false;
        }

        if (removed)
        {
            // La ligne a déjà disparu ; on recharge la page pour la compléter avec les demandes suivantes.
            await LoadAsync(Page);
        }
    }

    /// <summary>Affiche le motif d'échec. Renvoie true si la demande a été retirée de la liste (plus en attente).</summary>
    private bool ShowDecisionError(PendingSpaRequestDto request, SpaRequestDecisionError? error)
    {
        switch (error)
        {
            case SpaRequestDecisionError.RequestNotFound:
                RemoveFromList(request);
                ErrorMessage = RequestNotFoundMessage;
                return true;
            case SpaRequestDecisionError.TransitionNotAllowed:
                RemoveFromList(request);
                ErrorMessage = AlreadyDecidedMessage;
                return true;
            case SpaRequestDecisionError.StaffNotAllowed:
                ErrorMessage = StaffNotAllowedMessage;
                return false;
            case SpaRequestDecisionError.ReasonTooLong:
                ErrorMessage = ReasonTooLongMessage;
                return false;
            default:
                ErrorMessage = DecisionErrorMessage;
                return false;
        }
    }

    private void RemoveFromList(PendingSpaRequestDto request)
    {
        if (Requests.Remove(request))
        {
            TotalCount = Math.Max(0, TotalCount - 1);
        }

        SelectedRequest = null;
    }

    private static string DescribeSuccess(PendingSpaRequestDto request, bool confirmed)
    {
        var when = string.Create(CultureInfo.InvariantCulture,
            $"{request.RequestedDate:dd/MM/yyyy} à {request.RequestedTime:HH:mm}");
        return confirmed
            ? $"Demande n° {request.Id} du {when} confirmée. Le client est prévenu par e-mail."
            : $"Demande n° {request.Id} du {when} refusée. Le client est prévenu par e-mail.";
    }

    private void RaiseCommandsCanExecuteChanged()
    {
        RefreshCommand.RaiseCanExecuteChanged();
        PreviousPageCommand.RaiseCanExecuteChanged();
        NextPageCommand.RaiseCanExecuteChanged();
        ConfirmCommand.RaiseCanExecuteChanged();
        DeclineCommand.RaiseCanExecuteChanged();
    }
}
