using System.Diagnostics.CodeAnalysis;

namespace HotelBooking.Application.Accounts;

public sealed class RegisterCustomerResult
{
    private RegisterCustomerResult(UserDto? user, int? customerId, RegistrationError? error)
    {
        User = user;
        CustomerId = customerId;
        Error = error;
    }

    /// <summary>Compte créé. Null en cas d'échec.</summary>
    public UserDto? User { get; }

    /// <summary>Identifiant de la fiche Customer créée et liée au compte. Null en cas d'échec.</summary>
    public int? CustomerId { get; }

    /// <summary>Motif du refus. Null en cas de succès.</summary>
    public RegistrationError? Error { get; }

    [MemberNotNullWhen(true, nameof(User), nameof(CustomerId))]
    [MemberNotNullWhen(false, nameof(Error))]
    public bool Succeeded => User is not null;

    public static RegisterCustomerResult Success(UserDto user, int customerId)
        => new(user ?? throw new ArgumentNullException(nameof(user)), customerId, null);

    public static RegisterCustomerResult Failure(RegistrationError error) => new(null, null, error);
}
