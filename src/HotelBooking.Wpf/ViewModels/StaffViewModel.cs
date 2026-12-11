using System.Collections.ObjectModel;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Accounts;
using HotelBooking.Application.Staff;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Wpf.Mvvm;
using HotelBooking.Wpf.Session;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Wpf.ViewModels;

/// <summary>Choix d'un rôle du personnel dans la liste déroulante.</summary>
public sealed record RoleChoice(UserRole Role, string Label);

/// <summary>Ligne du personnel, mise en forme pour l'affichage.</summary>
public sealed record StaffRow(StaffMemberDto Member, string RoleLabel, string StatusLabel);

/// <summary>
/// Gestion des employés : liste paginée et recherchable, création, désactivation et réactivation.
/// Réservé aux administrateurs ; un autre compte voit un message d'accès et aucun appel n'est fait.
/// Le mot de passe saisi est transmis au service de comptes, puis effacé du formulaire.
/// </summary>
public sealed class StaffViewModel : ObservableObject
{
    public const string LoadErrorMessage =
        "Impossible de charger la liste des employés (base de données injoignable). Réessayez avec « Actualiser ».";

    public const string OperationErrorMessage = "L'opération n'a pas pu aboutir (erreur technique). Réessayez.";

    public const string NotAdminMessage = "La gestion des employés est réservée aux administrateurs.";

    public const string NotFoundMessage = "Ce compte n'existe plus. La liste a été actualisée.";

    public const string CannotDeactivateOwnMessage = "Vous ne pouvez pas désactiver votre propre compte.";

    public const string LastActiveAdminMessage = "Ce compte est le dernier administrateur actif : sa désactivation est refusée.";

    public const string InvalidRoleMessage = "Seuls les rôles Administrateur et Employé peuvent être attribués ici.";

    public const string EmailUsedMessage = "Un compte utilise déjà cet e-mail.";

    public const string InvalidEmailMessage = "L'e-mail n'est pas valide.";

    public static readonly string PasswordRuleMessage =
        $"Le mot de passe doit comporter entre {UserAccountRules.MinPasswordLength} et {UserAccountRules.MaxPasswordLength} caractères.";

    public const string NameRuleMessage = "Le prénom et le nom sont obligatoires (100 caractères au plus).";

    public const string CreatedMessage = "Compte créé.";

    public const int PageSize = StaffRules.DefaultPageSize;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IStaffSession _session;
    private readonly ILogger<StaffViewModel> _logger;

    private StaffRow? _selectedRow;
    private string _searchText = string.Empty;
    private int _page = 1;
    private int _totalCount;
    private int _totalPages;
    private bool _hasPrevious;
    private bool _hasNext;
    private string _newEmail = string.Empty;
    private string _newFirstName = string.Empty;
    private string _newLastName = string.Empty;
    private string _newPassword = string.Empty;
    private UserRole _newRole = UserRole.Employee;
    private string? _statusMessage;
    private string? _errorMessage;
    private bool _isBusy;

    public StaffViewModel(IServiceScopeFactory scopeFactory, IStaffSession session, ILogger<StaffViewModel> logger)
    {
        _scopeFactory = scopeFactory;
        _session = session;
        _logger = logger;

        RefreshCommand = new AsyncRelayCommand(() => LoadAsync(SelectedRow?.Member.Id), () => CanManage && !IsBusy);
        SearchCommand = new AsyncRelayCommand(SearchAsync, () => CanManage && !IsBusy);
        PreviousPageCommand = new AsyncRelayCommand(PreviousPageAsync, () => CanManage && !IsBusy && _hasPrevious);
        NextPageCommand = new AsyncRelayCommand(NextPageAsync, () => CanManage && !IsBusy && _hasNext);
        CreateCommand = new AsyncRelayCommand(CreateAsync, () => CanCreate);
        ToggleActiveCommand = new AsyncRelayCommand(ToggleActiveAsync, () => CanToggle);
    }

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand SearchCommand { get; }
    public AsyncRelayCommand PreviousPageCommand { get; }
    public AsyncRelayCommand NextPageCommand { get; }
    public AsyncRelayCommand CreateCommand { get; }
    public AsyncRelayCommand ToggleActiveCommand { get; }

    public ObservableCollection<StaffRow> Members { get; } = new();

    public IReadOnlyList<RoleChoice> RoleChoices { get; } = new[]
    {
        new RoleChoice(UserRole.Employee, RoleLabel(UserRole.Employee)),
        new RoleChoice(UserRole.Admin, RoleLabel(UserRole.Admin))
    };

    /// <summary>Confirmation avant désactivation (fournie par la vue). Par défaut : confirmé.</summary>
    public Func<string, bool> ConfirmDeactivate { get; set; } = _ => true;

    /// <summary>Tâche du chargement de la liste (attendue par les tests).</summary>
    public Task ListLoading { get; private set; } = Task.CompletedTask;

    public bool IsAdmin => _session.Current?.Role == UserRole.Admin;

    public bool ShowAccessDenied => !IsAdmin;

    public string? AccessMessage => ShowAccessDenied ? NotAdminMessage : null;

    private bool CanManage => IsAdmin;

    private int? OwnUserId => _session.Current?.UserId;

    public StaffRow? SelectedRow
    {
        get => _selectedRow;
        set
        {
            if (SetProperty(ref _selectedRow, value))
            {
                OnPropertyChanged(nameof(ToggleActiveLabel));
                RaiseCommandsCanExecuteChanged();
            }
        }
    }

    public string ToggleActiveLabel => SelectedRow?.Member.IsActive == false
        ? "Réactiver le compte"
        : "Désactiver le compte";

    public string SearchText
    {
        get => _searchText;
        set => SetProperty(ref _searchText, value ?? string.Empty);
    }

    public int Page => _page;

    public string PageLabel => $"Page {_page} sur {Math.Max(1, _totalPages)}";

    public string CountLabel => _totalCount switch
    {
        0 => "Aucun compte",
        1 => "1 compte",
        _ => $"{_totalCount} comptes"
    };

    public string NewEmail
    {
        get => _newEmail;
        set
        {
            if (SetProperty(ref _newEmail, value ?? string.Empty))
            {
                OnFormChanged();
            }
        }
    }

    public string NewFirstName
    {
        get => _newFirstName;
        set
        {
            if (SetProperty(ref _newFirstName, value ?? string.Empty))
            {
                OnFormChanged();
            }
        }
    }

    public string NewLastName
    {
        get => _newLastName;
        set
        {
            if (SetProperty(ref _newLastName, value ?? string.Empty))
            {
                OnFormChanged();
            }
        }
    }

    /// <summary>Renseigné par la vue (PasswordBox ne se lie pas). Effacé après une création réussie.</summary>
    public string NewPassword
    {
        get => _newPassword;
        set
        {
            if (SetProperty(ref _newPassword, value ?? string.Empty))
            {
                OnFormChanged();
            }
        }
    }

    public UserRole NewRole
    {
        get => _newRole;
        set
        {
            if (SetProperty(ref _newRole, value))
            {
                OnFormChanged();
            }
        }
    }

    public bool EmailValid => UserAccountRules.IsValidEmail(UserAccountRules.NormalizeEmail(NewEmail));

    public bool NamesValid => CustomerRules.IsValidName(NewFirstName.Trim()) && CustomerRules.IsValidName(NewLastName.Trim());

    public bool PasswordValid => UserAccountRules.IsValidPassword(NewPassword);

    public bool RoleValid => StaffRules.IsStaffRole(NewRole);

    /// <summary>Premier problème du formulaire, affiché seulement quand le champ concerné est rempli.</summary>
    public string? FormError
    {
        get
        {
            if (NewEmail.Trim().Length > 0 && !EmailValid)
            {
                return InvalidEmailMessage;
            }

            if (NewPassword.Length > 0 && !PasswordValid)
            {
                return PasswordRuleMessage;
            }

            if ((NewFirstName.Trim().Length > 0 || NewLastName.Trim().Length > 0) && !NamesValid)
            {
                return NameRuleMessage;
            }

            return RoleValid ? null : InvalidRoleMessage;
        }
    }

    private bool CanCreate => CanManage && !IsBusy && EmailValid && NamesValid && PasswordValid && RoleValid;

    private bool CanToggle => CanManage
        && !IsBusy
        && SelectedRow is { } row
        && row.Member.Id != OwnUserId;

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

    /// <summary>Recharge la page courante, en gardant le compte choisi s'il est encore dans la liste.</summary>
    public async Task LoadAsync(int? keepUserId = null)
    {
        if (!IsAdmin)
        {
            Members.Clear();
            SelectedRow = null;
            _totalCount = 0;
            _totalPages = 0;
            _hasPrevious = false;
            _hasNext = false;
            RaiseListProperties();
            RaiseCommandsCanExecuteChanged();
            return;
        }

        IsBusy = true;
        try
        {
            var staffUserId = _session.Current!.UserId;
            await using var scope = _scopeFactory.CreateAsyncScope();
            var result = await scope.ServiceProvider.GetRequiredService<IStaffManagement>()
                .GetStaffAsync(staffUserId, SearchText, _page, PageSize);

            _page = result.Page;
            _totalCount = result.TotalCount;
            _totalPages = result.TotalPages;
            _hasPrevious = result.HasPrevious;
            _hasNext = result.HasNext;

            Members.Clear();
            foreach (var member in result.Items)
            {
                Members.Add(ToRow(member));
            }

            SelectedRow = keepUserId is null ? null : Members.FirstOrDefault(r => r.Member.Id == keepUserId);
            RaiseListProperties();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec du chargement de la liste du personnel");
            ErrorMessage = LoadErrorMessage;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task SearchAsync()
    {
        ClearMessages();
        _page = 1;
        await LoadAsync();
    }

    private async Task PreviousPageAsync()
    {
        ClearMessages();
        _page = Math.Max(1, _page - 1);
        await LoadAsync();
    }

    private async Task NextPageAsync()
    {
        ClearMessages();
        _page++;
        await LoadAsync();
    }

    private async Task CreateAsync()
    {
        ClearMessages();
        if (!IsAdmin)
        {
            ErrorMessage = NotAdminMessage;
            return;
        }

        if (!CanCreate)
        {
            ErrorMessage = FormError ?? InvalidRoleMessage;
            return;
        }

        var staffUserId = _session.Current?.UserId ?? 0;
        var request = new CreateStaffRequest(NewEmail, NewPassword, NewFirstName.Trim(), NewLastName.Trim(), NewRole);
        var result = await RunAsync(service => service.CreateAsync(staffUserId, request));
        if (result is not { Succeeded: true } created)
        {
            return;
        }

        StatusMessage = CreatedMessage;
        NewEmail = string.Empty;
        NewFirstName = string.Empty;
        NewLastName = string.Empty;
        NewPassword = string.Empty;
        NewRole = UserRole.Employee;
        _page = 1;
        await LoadAsync(created.Member!.Id);
    }

    private async Task ToggleActiveAsync()
    {
        var row = SelectedRow;
        if (row is null)
        {
            return;
        }

        ClearMessages();
        if (!IsAdmin)
        {
            ErrorMessage = NotAdminMessage;
            return;
        }

        var member = row.Member;
        var activate = !member.IsActive;
        if (!activate && !ConfirmDeactivate($"{member.FirstName} {member.LastName}"))
        {
            return;
        }

        var staffUserId = _session.Current?.UserId ?? 0;
        var result = await RunAsync(service => service.SetActiveAsync(staffUserId, member.Id, activate));
        if (result is { Succeeded: true })
        {
            StatusMessage = activate ? "Compte réactivé." : "Compte désactivé.";
            await LoadAsync(member.Id);
        }
    }

    /// <summary>
    /// Exécute une opération dans sa propre portée et affiche le refus éventuel. Renvoie null en cas de panne technique.
    /// </summary>
    private async Task<StaffResult?> RunAsync(Func<IStaffManagement, Task<StaffResult>> operation)
    {
        StaffResult? result = null;
        IsBusy = true;
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            result = await operation(scope.ServiceProvider.GetRequiredService<IStaffManagement>());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec technique de l'opération sur les comptes du personnel");
            ErrorMessage = OperationErrorMessage;
        }
        finally
        {
            IsBusy = false;
        }

        if (result is null)
        {
            return null;
        }

        if (!result.Succeeded)
        {
            _logger.LogInformation("Opération sur un compte du personnel non appliquée : {StaffError}", result.Error);
            ErrorMessage = DescribeError(result);
            if (result.Error == StaffError.NotFound)
            {
                await LoadAsync();
            }
        }

        return result;
    }

    private static string DescribeError(StaffResult result) => result.Error switch
    {
        StaffError.NotAuthorized => NotAdminMessage,
        StaffError.NotFound => NotFoundMessage,
        StaffError.InvalidRole => InvalidRoleMessage,
        StaffError.CannotDeactivateOwnAccount => CannotDeactivateOwnMessage,
        StaffError.LastActiveAdmin => LastActiveAdminMessage,
        StaffError.AccountRejected => result.AccountError switch
        {
            UserAccountError.EmailAlreadyUsed => EmailUsedMessage,
            UserAccountError.InvalidEmail => InvalidEmailMessage,
            UserAccountError.PasswordTooShort or UserAccountError.PasswordTooLong => PasswordRuleMessage,
            UserAccountError.NameRequired => NameRuleMessage,
            UserAccountError.RoleRequired => InvalidRoleMessage,
            _ => OperationErrorMessage
        },
        _ => OperationErrorMessage
    };

    public static string RoleLabel(UserRole role) => role switch
    {
        UserRole.Admin => "Administrateur",
        UserRole.Employee => "Employé",
        _ => role.ToString()
    };

    private static StaffRow ToRow(StaffMemberDto member)
        => new(member, RoleLabel(member.Role), member.IsActive ? "Actif" : "Désactivé");

    private void OnFormChanged()
    {
        OnPropertyChanged(nameof(FormError));
        CreateCommand.RaiseCanExecuteChanged();
    }

    private void ClearMessages()
    {
        StatusMessage = null;
        ErrorMessage = null;
    }

    private void RaiseListProperties()
    {
        OnPropertyChanged(nameof(PageLabel));
        OnPropertyChanged(nameof(CountLabel));
        OnPropertyChanged(nameof(ToggleActiveLabel));
    }

    private void RaiseCommandsCanExecuteChanged()
    {
        OnPropertyChanged(nameof(IsAdmin));
        OnPropertyChanged(nameof(ShowAccessDenied));
        OnPropertyChanged(nameof(AccessMessage));
        RefreshCommand.RaiseCanExecuteChanged();
        SearchCommand.RaiseCanExecuteChanged();
        PreviousPageCommand.RaiseCanExecuteChanged();
        NextPageCommand.RaiseCanExecuteChanged();
        CreateCommand.RaiseCanExecuteChanged();
        ToggleActiveCommand.RaiseCanExecuteChanged();
    }
}
