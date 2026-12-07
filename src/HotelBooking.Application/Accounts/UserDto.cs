using HotelBooking.Domain.Enums;

namespace HotelBooking.Application.Accounts;

/// <summary>Compte en lecture. Ni mot de passe ni hash.</summary>
public sealed record UserDto(
    int Id,
    string Email,
    string FirstName,
    string LastName,
    UserRole Role,
    bool IsActive,
    DateTime CreatedAtUtc);
