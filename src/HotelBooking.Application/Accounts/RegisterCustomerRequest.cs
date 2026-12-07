namespace HotelBooking.Application.Accounts;

/// <summary>Demande d'inscription d'un client depuis le front-office.</summary>
public sealed record RegisterCustomerRequest(
    string Email,
    string Password,
    string FirstName,
    string LastName,
    string Phone)
{
    /// <summary>Ni mot de passe ni donnée personnelle dans la représentation textuelle (logs, débogage).</summary>
    public override string ToString() => nameof(RegisterCustomerRequest);
}
