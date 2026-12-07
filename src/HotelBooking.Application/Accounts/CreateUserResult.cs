using System.Diagnostics.CodeAnalysis;

namespace HotelBooking.Application.Accounts;

public sealed class CreateUserResult
{
    private CreateUserResult(UserDto? user, UserAccountError? error)
    {
        User = user;
        Error = error;
    }

    /// <summary>Compte créé. Null en cas d'échec.</summary>
    public UserDto? User { get; }

    /// <summary>Motif du refus. Null en cas de succès.</summary>
    public UserAccountError? Error { get; }

    [MemberNotNullWhen(true, nameof(User))]
    [MemberNotNullWhen(false, nameof(Error))]
    public bool Succeeded => User is not null;

    public static CreateUserResult Success(UserDto user)
        => new(user ?? throw new ArgumentNullException(nameof(user)), null);

    public static CreateUserResult Failure(UserAccountError error) => new(null, error);
}
