using System.Collections.ObjectModel;
using System.Globalization;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Alerts;
using HotelBooking.Application.Payments;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Wpf.Mvvm;
using HotelBooking.Wpf.Session;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Wpf.ViewModels;

/// <summary>Choix d'un mode de paiement dans la liste déroulante.</summary>
public sealed record PaymentMethodChoice(PaymentMethod Method, string Label);

/// <summary>Ligne d'un paiement, mise en forme pour l'affichage (date locale, montant en euros).</summary>
public sealed record PaymentRow(string PaidOn, string Amount, string Method, string Reference);

/// <summary>
/// Paiements et alertes du jour. Réservé aux comptes Admin : un autre compte voit un message d'accès et aucun appel n'est fait.
/// Une opération = une portée DI. Journaux : identifiants et codes d'erreur uniquement.
/// </summary>
public sealed class PaymentsViewModel : ObservableObject
{
    public const string LoadErrorMessage =
        "Impossible de charger les paiements et alertes (base de données injoignable). Réessayez avec « Actualiser ».";

    public const string PaymentsErrorMessage = "Impossible de charger les paiements de cette réservation.";

    public const string OperationErrorMessage = "L'opération n'a pas pu aboutir (erreur technique). Réessayez.";

    public const string NotAdminMessage =
        "Cette section est réservée aux administrateurs. Connectez-vous avec un compte Admin pour enregistrer des paiements.";

    public const string NotFoundMessage = "Cette réservation n'existe plus. La liste a été actualisée.";

    public const string CancelledMessage = "Cette réservation est annulée : aucun paiement ne peut y être enregistré.";

    public const string NoReservationMessage = "Choisissez une réservation dans la liste.";

    public const string InvalidAmountMessage = "Saisissez un montant supérieur à 0, avec au plus deux décimales (ex. 120,50).";

    public const string AmountExceedsBalanceMessage = "Le montant dépasse le solde restant.";

    public const string NoBalanceMessage = "Cette réservation est entièrement payée.";

    public const string InvalidReferenceMessage = "La référence ne doit pas dépasser 100 caractères.";

    private static readonly CultureInfo FrenchCulture = CultureInfo.GetCultureInfo("fr-FR");

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IStaffSession _session;
    private readonly ILogger<PaymentsViewModel> _logger;

    private OpenReservationDto? _selectedReservation;
    private ReservationPaymentsDto? _summary;
    private string _amountText = string.Empty;
    private PaymentMethod _selectedMethod = PaymentMethod.Card;
    private string _referenceText = string.Empty;
    private string? _statusMessage;
    private string? _errorMessage;
    private bool _isBusy;

    public PaymentsViewModel(
        IServiceScopeFactory scopeFactory,
        IStaffSession session,
        ILogger<PaymentsViewModel> logger)
    {
        _scopeFactory = scopeFactory;
        _session = session;
        _logger = logger;

        RefreshCommand = new AsyncRelayCommand(RefreshAsync, () => CanManage && !IsBusy);
        RecordPaymentCommand = new AsyncRelayCommand(RecordAsync, () => CanRecord);
    }

    public AsyncRelayCommand RefreshCommand { get; }

    public AsyncRelayCommand RecordPaymentCommand { get; }

    public ObservableCollection<OperationalAlertDto> Alerts { get; } = new();

    public ObservableCollection<OpenReservationDto> OpenReservations { get; } = new();

    public ObservableCollection<PaymentRow> Payments { get; } = new();

    public IReadOnlyList<PaymentMethodChoice> MethodChoices { get; } = new[]
    {
        new PaymentMethodChoice(PaymentMethod.Cash, MethodLabel(PaymentMethod.Cash)),
        new PaymentMethodChoice(PaymentMethod.Card, MethodLabel(PaymentMethod.Card)),
        new PaymentMethodChoice(PaymentMethod.BankTransfer, MethodLabel(PaymentMethod.BankTransfer)),
        new PaymentMethodChoice(PaymentMethod.Online, MethodLabel(PaymentMethod.Online))
    };

    /// <summary>Tâche du chargement des paiements de la réservation sélectionnée (attendue par les tests).</summary>
    public Task PaymentsLoading { get; private set; } = Task.CompletedTask;

    /// <summary>Vrai pour le compte Admin connecté. Lu à chaque appel.</summary>
    public bool IsAdmin => _session.Current?.Role == UserRole.Admin;

    public bool ShowAccessDenied => !IsAdmin;

    public string? AccessMessage => ShowAccessDenied ? NotAdminMessage : null;

    private bool CanManage => IsAdmin;

    public OpenReservationDto? SelectedReservation
    {
        get => _selectedReservation;
        set
        {
            if (!SetProperty(ref _selectedReservation, value))
            {
                return;
            }

            _summary = null;
            Payments.Clear();
            PaymentsLoading = value is null ? Task.CompletedTask : LoadPaymentsAsync(value.Id);
            RaiseSelectionProperties();
            RaiseCommandsCanExecuteChanged();
        }
    }

    public string SelectionTitle => SelectedReservation is null
        ? "Choisissez une réservation dans la liste."
        : $"Réservation {SelectedReservation.Reference} — {SelectedReservation.CustomerName}";

    /// <summary>Solde restant, d'après le détail chargé si disponible, sinon d'après la liste.</summary>
    public string BalanceLabel => GetCurrentBalance() is { } balance
        ? $"Solde restant : {Money(balance)}"
        : string.Empty;

    public string AmountText
    {
        get => _amountText;
        set
        {
            if (SetProperty(ref _amountText, value ?? string.Empty))
            {
                OnFormChanged();
            }
        }
    }

    public PaymentMethod SelectedMethod
    {
        get => _selectedMethod;
        set => SetProperty(ref _selectedMethod, value);
    }

    public string ReferenceText
    {
        get => _referenceText;
        set
        {
            if (SetProperty(ref _referenceText, value ?? string.Empty))
            {
                OnFormChanged();
            }
        }
    }

    public string? AmountError
    {
        get
        {
            if (SelectedReservation is null || string.IsNullOrWhiteSpace(AmountText))
            {
                return null;
            }

            if (ParsedAmount is not { } amount)
            {
                return InvalidAmountMessage;
            }

            var balance = GetCurrentBalance() ?? 0m;
            if (balance <= 0m)
            {
                return NoBalanceMessage;
            }

            return amount > balance ? AmountExceedsBalanceMessage : null;
        }
    }

    public string? ReferenceError => PaymentRules.IsValidReference(ReferenceText) ? null : InvalidReferenceMessage;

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
                RaiseCommandsCanExecuteChanged();
            }
        }
    }

    public string AlertCountLabel => Alerts.Count switch
    {
        0 => "Aucune alerte pour aujourd'hui ni pour les jours à venir.",
        1 => "1 alerte",
        _ => $"{Alerts.Count} alertes"
    };

    public string OpenCountLabel => OpenReservations.Count switch
    {
        0 => "Aucune réservation en cours ou à venir",
        1 => "1 réservation en cours ou à venir",
        _ => $"{OpenReservations.Count} réservations en cours ou à venir"
    };

    /// <summary>Recharge les alertes et les réservations, en gardant la réservation choisie si elle existe encore.</summary>
    public async Task LoadAsync(int? selectReservationId = null)
    {
        if (!IsAdmin)
        {
            Alerts.Clear();
            OpenReservations.Clear();
            SelectedReservation = null;
            RaiseListProperties();
            RaiseCommandsCanExecuteChanged();
            return;
        }

        IsBusy = true;
        try
        {
            var staffUserId = _session.Current!.UserId;
            await using var scope = _scopeFactory.CreateAsyncScope();
            var services = scope.ServiceProvider;
            var alerts = await services.GetRequiredService<IOperationalAlerts>().GetAlertsAsync(staffUserId);
            var open = await services.GetRequiredService<IPaymentManagement>().GetOpenReservationsAsync(staffUserId);

            Alerts.Clear();
            foreach (var alert in alerts)
            {
                Alerts.Add(alert);
            }

            OpenReservations.Clear();
            foreach (var reservation in open)
            {
                OpenReservations.Add(reservation);
            }

            SelectedReservation = selectReservationId is null
                ? null
                : OpenReservations.FirstOrDefault(r => r.Id == selectReservationId);
            RaiseListProperties();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec du chargement des paiements et alertes");
            ErrorMessage = LoadErrorMessage;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static string MethodLabel(PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => "Espèces",
        PaymentMethod.Card => "Carte bancaire",
        PaymentMethod.BankTransfer => "Virement",
        PaymentMethod.Online => "En ligne",
        _ => method.ToString()
    };

    public static string Money(decimal value) => value.ToString("0.00", FrenchCulture) + " €";

    private bool CanRecord => CanManage
        && !IsBusy
        && SelectedReservation is not null
        && ParsedAmount is { } amount
        && GetCurrentBalance() is { } balance
        && PaymentRules.IsWithinBalance(amount, balance)
        && ReferenceError is null;

    /// <summary>Montant saisi, accepté avec une virgule ou un point, s'il respecte les règles de montant.</summary>
    private decimal? ParsedAmount
    {
        get
        {
            var text = AmountText.Trim().Replace(',', '.');
            if (!decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
            {
                return null;
            }

            return PaymentRules.IsValidAmount(value) ? value : null;
        }
    }

    private decimal? GetCurrentBalance()
    {
        if (SelectedReservation is null)
        {
            return null;
        }

        return Summary?.Balance ?? SelectedReservation.Balance;
    }

    public ReservationPaymentsDto? Summary => _summary;

    private async Task RefreshAsync()
    {
        ClearMessages();
        await LoadAsync(SelectedReservation?.Id);
    }

    private async Task RecordAsync()
    {
        ClearMessages();
        var reservation = SelectedReservation;
        if (!IsAdmin)
        {
            ErrorMessage = NotAdminMessage;
            return;
        }

        if (reservation is null)
        {
            ErrorMessage = NoReservationMessage;
            return;
        }

        if (ParsedAmount is not { } amount)
        {
            ErrorMessage = InvalidAmountMessage;
            return;
        }

        var request = new RecordPaymentRequest(amount, SelectedMethod, TextRules.NormalizeOptional(ReferenceText));
        var staffUserId = _session.Current?.UserId ?? 0;

        PaymentResult? result = null;
        IsBusy = true;
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            result = await scope.ServiceProvider.GetRequiredService<IPaymentManagement>()
                .RecordPaymentAsync(staffUserId, reservation.Id, request);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec technique de l'enregistrement d'un paiement sur la réservation {ReservationId}", reservation.Id);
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
                "Paiement non enregistré sur la réservation {ReservationId} : {PaymentError}", reservation.Id, result.Error);
            ErrorMessage = DescribeError(result.Error);
            await LoadAsync(result.Error is PaymentError.NotFound or PaymentError.ReservationCancelled ? null : reservation.Id);
            return;
        }

        StatusMessage = $"Paiement de {Money(amount)} enregistré.";
        AmountText = string.Empty;
        ReferenceText = string.Empty;
        await LoadAsync(reservation.Id);
    }

    private async Task LoadPaymentsAsync(int reservationId)
    {
        if (!IsAdmin)
        {
            return;
        }

        try
        {
            var staffUserId = _session.Current!.UserId;
            await using var scope = _scopeFactory.CreateAsyncScope();
            var summary = await scope.ServiceProvider.GetRequiredService<IPaymentManagement>()
                .GetReservationPaymentsAsync(staffUserId, reservationId);

            // La sélection a pu changer pendant le chargement : on ignore alors ce résultat.
            if (SelectedReservation?.Id != reservationId)
            {
                return;
            }

            _summary = summary;
            Payments.Clear();
            if (summary is not null)
            {
                foreach (var payment in summary.Payments)
                {
                    Payments.Add(new PaymentRow(
                        payment.PaidAtUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture),
                        Money(payment.Amount),
                        MethodLabel(payment.Method),
                        payment.Reference ?? string.Empty));
                }
            }

            RaiseSelectionProperties();
            RaiseCommandsCanExecuteChanged();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec du chargement des paiements de la réservation {ReservationId}", reservationId);
            if (SelectedReservation?.Id == reservationId)
            {
                ErrorMessage = PaymentsErrorMessage;
            }
        }
    }

    private static string DescribeError(PaymentError? error) => error switch
    {
        PaymentError.NotFound => NotFoundMessage,
        PaymentError.ReservationCancelled => CancelledMessage,
        PaymentError.InvalidAmount => InvalidAmountMessage,
        PaymentError.InvalidReference => InvalidReferenceMessage,
        PaymentError.AmountExceedsBalance => AmountExceedsBalanceMessage,
        PaymentError.NotAuthorized => NotAdminMessage,
        _ => OperationErrorMessage
    };

    private void OnFormChanged()
    {
        OnPropertyChanged(nameof(AmountError));
        OnPropertyChanged(nameof(ReferenceError));
        RecordPaymentCommand.RaiseCanExecuteChanged();
    }

    private void ClearMessages()
    {
        StatusMessage = null;
        ErrorMessage = null;
    }

    private void RaiseSelectionProperties()
    {
        OnPropertyChanged(nameof(SelectionTitle));
        OnPropertyChanged(nameof(BalanceLabel));
        OnPropertyChanged(nameof(AmountError));
    }

    private void RaiseListProperties()
    {
        OnPropertyChanged(nameof(AlertCountLabel));
        OnPropertyChanged(nameof(OpenCountLabel));
    }

    private void RaiseCommandsCanExecuteChanged()
    {
        OnPropertyChanged(nameof(IsAdmin));
        OnPropertyChanged(nameof(ShowAccessDenied));
        OnPropertyChanged(nameof(AccessMessage));
        RefreshCommand.RaiseCanExecuteChanged();
        RecordPaymentCommand.RaiseCanExecuteChanged();
    }
}
