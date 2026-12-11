using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Exports;
using HotelBooking.Application.Reservations;
using HotelBooking.Domain.Enums;
using HotelBooking.Wpf.Dialogs;
using HotelBooking.Wpf.Mvvm;
using HotelBooking.Wpf.Session;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Wpf.ViewModels;

/// <summary>Une ligne de la liste des réservations, déjà mise en forme pour l'affichage.</summary>
public sealed record ReservationRow(
    int Id,
    string Reference,
    string Client,
    string Room,
    string CheckIn,
    string CheckOut,
    string Status,
    string Total);

/// <summary>
/// Réservations du back-office : liste en lecture seule, pagination et enregistrement du bon PDF (QR Code).
/// Réservé aux Admin : un autre compte voit le message d'accès et aucun appel au service n'est fait.
/// Journaux : identifiants uniquement, jamais le nom du client ni le chemin du fichier.
/// </summary>
public sealed class ReservationsViewModel : ObservableObject
{
    public const int PageSize = 20;

    public const string NotAdminMessage = "Cette section est réservée aux administrateurs.";
    public const string LoadErrorMessage =
        "Impossible de charger les réservations (base de données injoignable). Réessayez avec « Actualiser ».";
    public const string VoucherErrorMessage =
        "Le bon de réservation n'a pas pu être généré. Réessayez, ou consultez le journal.";
    public const string VoucherNotFoundMessage =
        "Cette réservation est introuvable : la liste a peut-être changé. Actualisez-la.";
    public const string ExportUnavailableMessage =
        "L'export n'a pas pu être généré. Vérifiez votre accès administrateur.";
    public const string ExportErrorMessage =
        "L'export a échoué. Réessayez, ou consultez le journal.";

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IStaffSession _session;
    private readonly IVoucherFileDialog _fileDialog;
    private readonly IFileSaveDialog _exportDialog;
    private readonly ILogger<ReservationsViewModel> _logger;

    private ReservationRow? _selectedReservation;
    private string? _errorMessage;
    private string? _statusMessage;
    private bool _isBusy;
    private int _page = 1;
    private int _totalPages;
    private int _totalCount;

    public ReservationsViewModel(
        IServiceScopeFactory scopeFactory,
        IStaffSession session,
        IVoucherFileDialog fileDialog,
        IFileSaveDialog exportDialog,
        ILogger<ReservationsViewModel> logger)
    {
        _scopeFactory = scopeFactory;
        _session = session;
        _fileDialog = fileDialog;
        _exportDialog = exportDialog;
        _logger = logger;

        RefreshCommand = new AsyncRelayCommand(() => LoadAsync(Page), () => CanUse);
        PreviousPageCommand = new AsyncRelayCommand(() => LoadAsync(Page - 1), () => CanUse && Page > 1);
        NextPageCommand = new AsyncRelayCommand(() => LoadAsync(Page + 1), () => CanUse && Page < TotalPages);
        DownloadVoucherCommand = new AsyncRelayCommand(DownloadVoucherAsync, () => CanUse && SelectedReservation is not null);
        ExportExcelCommand = new AsyncRelayCommand(() => ExportAsync(ReservationExportFormat.Excel), () => CanUse);
        ExportCsvCommand = new AsyncRelayCommand(() => ExportAsync(ReservationExportFormat.Csv), () => CanUse);
    }

    /// <summary>Vrai pour le compte Admin connecté, lu à chaque appel.</summary>
    public bool IsAdmin => _session.Current?.Role == UserRole.Admin;

    private bool CanUse => IsAdmin && !IsBusy;

    public bool ShowAccessDenied => !IsAdmin;

    public string? AccessMessage => ShowAccessDenied ? NotAdminMessage : null;

    public ObservableCollection<ReservationRow> Reservations { get; } = new();

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand PreviousPageCommand { get; }
    public AsyncRelayCommand NextPageCommand { get; }
    public AsyncRelayCommand DownloadVoucherCommand { get; }
    public AsyncRelayCommand ExportExcelCommand { get; }
    public AsyncRelayCommand ExportCsvCommand { get; }

    public ReservationRow? SelectedReservation
    {
        get => _selectedReservation;
        set
        {
            if (SetProperty(ref _selectedReservation, value))
            {
                RaiseState();
            }
        }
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

    /// <summary>Confirmation après un enregistrement réussi du bon.</summary>
    public string? StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public bool HasStatus => !string.IsNullOrEmpty(StatusMessage);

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

    /// <summary>Message « aucune réservation » : seulement une fois le chargement terminé, sans erreur.</summary>
    public bool ShowEmptyState => IsAdmin && !IsBusy && !HasError && TotalCount == 0;

    public string CountLabel => !IsAdmin ? string.Empty : TotalCount switch
    {
        0 => "Aucune réservation enregistrée",
        1 => "1 réservation",
        _ => $"{TotalCount} réservations"
    };

    public string PageLabel => TotalPages <= 1 ? "Page 1 sur 1" : $"Page {Page} sur {TotalPages}";

    /// <summary>Charge la page demandée, bornée à la dernière page existante. Un non-Admin ne déclenche aucun appel.</summary>
    public async Task LoadAsync(int page)
    {
        var staff = _session.Current;
        if (staff is null || staff.Role != UserRole.Admin)
        {
            Reservations.Clear();
            SelectedReservation = null;
            TotalCount = 0;
            TotalPages = 0;
            Page = 1;
            ErrorMessage = null;
            return;
        }

        page = Math.Max(1, page);
        ErrorMessage = null;
        StatusMessage = null;
        IsBusy = true;
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<IReservationBackOffice>();
            var result = await service.SearchAsync(staff.UserId, page, PageSize);

            // Page devenue vide (réservations supprimées entre-temps) : retour à la dernière page existante.
            if (result.Items.Count == 0 && result.TotalCount > 0 && page > result.TotalPages)
            {
                result = await service.SearchAsync(staff.UserId, result.TotalPages, PageSize);
            }

            SelectedReservation = null;
            Reservations.Clear();
            foreach (var reservation in result.Items)
            {
                Reservations.Add(ToRow(reservation));
            }

            TotalCount = result.TotalCount;
            TotalPages = result.TotalPages;
            Page = result.Page;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec du chargement des réservations (page {Page})", page);
            ErrorMessage = LoadErrorMessage;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Génère le bon de la réservation sélectionnée et l'enregistre à l'emplacement choisi. Annuler la boîte
    /// d'enregistrement n'écrit rien. Un refus d'accès ou une réservation introuvable est signalé à l'écran.
    /// </summary>
    private async Task DownloadVoucherAsync()
    {
        var staff = _session.Current;
        var selected = SelectedReservation;
        if (staff is null || staff.Role != UserRole.Admin || selected is null)
        {
            return;
        }

        ErrorMessage = null;
        StatusMessage = null;
        IsBusy = true;
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var vouchers = scope.ServiceProvider.GetRequiredService<IReservationVoucherService>();
            var file = await vouchers.CreateForStaffAsync(staff.UserId, selected.Id);
            if (file is null)
            {
                ErrorMessage = VoucherNotFoundMessage;
                return;
            }

            var path = _fileDialog.ChooseSavePath(file.FileName);
            if (path is null)
            {
                return;
            }

            await File.WriteAllBytesAsync(path, file.Content);
            StatusMessage = $"Bon de réservation {selected.Reference} enregistré.";
            _logger.LogInformation("Bon de la réservation {ReservationId} enregistré par le compte {UserId}", selected.Id, staff.UserId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec de la génération du bon de la réservation {ReservationId}", selected.Id);
            ErrorMessage = VoucherErrorMessage;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Exporte toutes les réservations au format demandé et l'enregistre à l'emplacement choisi.
    /// Annuler la boîte d'enregistrement n'écrit rien. Les données personnelles ne sont jamais journalisées.
    /// </summary>
    private async Task ExportAsync(ReservationExportFormat format)
    {
        var staff = _session.Current;
        if (staff is null || staff.Role != UserRole.Admin)
        {
            return;
        }

        ErrorMessage = null;
        StatusMessage = null;
        IsBusy = true;
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var exports = scope.ServiceProvider.GetRequiredService<IReservationExportService>();
            var file = await exports.ExportAsync(staff.UserId, format);
            if (file is null)
            {
                ErrorMessage = ExportUnavailableMessage;
                return;
            }

            var (filter, extension) = format == ReservationExportFormat.Excel
                ? ("Classeur Excel (*.xlsx)|*.xlsx", ".xlsx")
                : ("Fichier CSV (*.csv)|*.csv", ".csv");

            var path = _exportDialog.ChooseSavePath(file.FileName, filter, extension);
            if (path is null)
            {
                return;
            }

            await File.WriteAllBytesAsync(path, file.Content);
            StatusMessage = $"Export enregistré : {file.FileName}.";
            _logger.LogInformation("Export {Format} des réservations enregistré par le compte {UserId}", format, staff.UserId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec de l'export des réservations ({Format})", format);
            ErrorMessage = ExportErrorMessage;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static ReservationRow ToRow(ReservationListItemDto reservation) => new(
        reservation.Id,
        reservation.Reference,
        reservation.CustomerName,
        reservation.RoomNumber,
        reservation.CheckIn.ToString("dd/MM/yyyy", French),
        reservation.CheckOut.ToString("dd/MM/yyyy", French),
        StatusLabel(reservation.Status),
        reservation.TotalAmount.ToString("C", French));

    private static string StatusLabel(ReservationStatus status) => status switch
    {
        ReservationStatus.Pending => "En attente",
        ReservationStatus.Confirmed => "Confirmée",
        ReservationStatus.CheckedIn => "Séjour en cours",
        ReservationStatus.CheckedOut => "Séjour terminé",
        ReservationStatus.Cancelled => "Annulée",
        ReservationStatus.NoShow => "Non présenté",
        _ => status.ToString()
    };

    private void RaiseState()
    {
        OnPropertyChanged(nameof(HasError));
        OnPropertyChanged(nameof(HasStatus));
        OnPropertyChanged(nameof(ShowLoadingState));
        OnPropertyChanged(nameof(ShowEmptyState));
        OnPropertyChanged(nameof(CountLabel));
        OnPropertyChanged(nameof(PageLabel));
        RefreshCommand.RaiseCanExecuteChanged();
        PreviousPageCommand.RaiseCanExecuteChanged();
        NextPageCommand.RaiseCanExecuteChanged();
        DownloadVoucherCommand.RaiseCanExecuteChanged();
        ExportExcelCommand.RaiseCanExecuteChanged();
        ExportCsvCommand.RaiseCanExecuteChanged();
    }
}
