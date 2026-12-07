using System.Diagnostics.CodeAnalysis;

namespace HotelBooking.Application.Accounts;

public enum CreateFirstAdminStatus
{
    /// <summary>Le premier administrateur a été créé.</summary>
    Created,
    /// <summary>Un compte de rôle Admin existe déjà : rien n'a été créé.</summary>
    AdminAlreadyExists,
    /// <summary>Données du compte refusées : voir Error.</summary>
    Failed
}

public sealed class CreateFirstAdminResult
{
    private static readonly CreateFirstAdminResult AlreadyExistsInstance =
        new(CreateFirstAdminStatus.AdminAlreadyExists, null, null);

    private CreateFirstAdminResult(CreateFirstAdminStatus status, UserDto? user, UserAccountError? error)
    {
        Status = status;
        User = user;
        Error = error;
    }

    public CreateFirstAdminStatus Status { get; }

    /// <summary>Compte créé. Renseigné seulement si Status vaut Created.</summary>
    public UserDto? User { get; }

    /// <summary>Motif du refus. Renseigné seulement si Status vaut Failed.</summary>
    public UserAccountError? Error { get; }

    [MemberNotNullWhen(true, nameof(User))]
    public bool Succeeded => Status == CreateFirstAdminStatus.Created;

    public static CreateFirstAdminResult Created(UserDto user)
        => new(CreateFirstAdminStatus.Created, user ?? throw new ArgumentNullException(nameof(user)), null);

    public static CreateFirstAdminResult AlreadyExists() => AlreadyExistsInstance;

    public static CreateFirstAdminResult Failed(UserAccountError error)
        => new(CreateFirstAdminStatus.Failed, null, error);
}
