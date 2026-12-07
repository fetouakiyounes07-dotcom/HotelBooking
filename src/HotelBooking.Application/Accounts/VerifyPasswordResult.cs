using System.Diagnostics.CodeAnalysis;

namespace HotelBooking.Application.Accounts;

/// <summary>
/// Résultat de vérification. L'échec est volontairement générique :
/// il ne dit pas si l'e-mail est inconnu, le compte inactif ou le mot de passe faux.
/// </summary>
public sealed class VerifyPasswordResult
{
    private static readonly VerifyPasswordResult FailedInstance = new(null);

    private VerifyPasswordResult(UserDto? user)
    {
        User = user;
    }

    /// <summary>Compte authentifié. Null en cas d'échec.</summary>
    public UserDto? User { get; }

    [MemberNotNullWhen(true, nameof(User))]
    public bool Succeeded => User is not null;

    public static VerifyPasswordResult Success(UserDto user)
        => new(user ?? throw new ArgumentNullException(nameof(user)));

    public static VerifyPasswordResult Failed() => FailedInstance;
}
