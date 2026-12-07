using HotelBooking.Domain.Enums;

namespace HotelBooking.Application.Accounts;

/// <summary>
/// Demande de création de compte. Role est nullable pour détecter un rôle absent
/// au lieu de recevoir la valeur par défaut de l'enum.
/// </summary>
public sealed record CreateUserRequest(
    string Email,
    string Password,
    string FirstName,
    string LastName,
    UserRole? Role)
{
    /// <summary>Le mot de passe n'apparaît jamais dans la représentation textuelle (logs, débogage).</summary>
    public override string ToString()
        => $"{nameof(CreateUserRequest)} {{ Role = {Role} }}";
}
