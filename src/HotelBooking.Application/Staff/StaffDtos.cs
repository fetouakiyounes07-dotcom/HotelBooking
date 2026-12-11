using HotelBooking.Application.Accounts;
using HotelBooking.Domain.Enums;

namespace HotelBooking.Application.Staff;

/// <summary>Membre du personnel en lecture. Ni mot de passe ni hash.</summary>
public sealed record StaffMemberDto(
    int Id,
    string Email,
    string FirstName,
    string LastName,
    UserRole Role,
    bool IsActive,
    DateTime CreatedAtUtc);

/// <summary>Demande de création d'un employé ou d'un administrateur.</summary>
public sealed record CreateStaffRequest(
    string Email,
    string Password,
    string FirstName,
    string LastName,
    UserRole Role)
{
    /// <summary>Le mot de passe n'apparaît jamais dans la représentation textuelle (logs, débogage).</summary>
    public override string ToString() => $"{nameof(CreateStaffRequest)} {{ Role = {Role} }}";
}

public enum StaffError
{
    /// <summary>Le compte appelant n'est pas un administrateur actif.</summary>
    NotAuthorized,
    /// <summary>Compte introuvable, ou qui n'appartient pas au personnel.</summary>
    NotFound,
    /// <summary>Rôle demandé hors Admin et Employé.</summary>
    InvalidRole,
    /// <summary>Un administrateur tente de désactiver son propre compte.</summary>
    CannotDeactivateOwnAccount,
    /// <summary>Désactivation du dernier administrateur actif.</summary>
    LastActiveAdmin,
    /// <summary>Le service de comptes a refusé les données (e-mail déjà utilisé, mot de passe trop court...). Voir AccountError.</summary>
    AccountRejected
}

public sealed class StaffResult
{
    private StaffResult(StaffMemberDto? member, StaffError? error, UserAccountError? accountError)
    {
        Member = member;
        Error = error;
        AccountError = accountError;
    }

    /// <summary>Membre concerné. Null en cas d'échec.</summary>
    public StaffMemberDto? Member { get; }

    /// <summary>Motif du refus. Null en cas de succès.</summary>
    public StaffError? Error { get; }

    /// <summary>Détail du refus du service de comptes, renseigné si Error vaut AccountRejected.</summary>
    public UserAccountError? AccountError { get; }

    public bool Succeeded => Member is not null;

    public static StaffResult Success(StaffMemberDto member)
        => new(member ?? throw new ArgumentNullException(nameof(member)), null, null);

    public static StaffResult Failure(StaffError error, UserAccountError? accountError = null)
        => new(null, error, accountError);
}
