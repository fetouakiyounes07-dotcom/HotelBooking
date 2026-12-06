using HotelBooking.Domain.Common;
using HotelBooking.Domain.Enums;

namespace HotelBooking.Domain.Entities;

public class User : BaseEntity
{
    public string Email { get; set; } = string.Empty;

    /// <summary>Hash produit par PasswordHasher&lt;User&gt; (Infrastructure). Jamais de mot de passe en clair.</summary>
    public string PasswordHash { get; set; } = string.Empty;

    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>Navigation inverse du lien 1-1 ; la clé étrangère est Customer.UserId.</summary>
    public Customer? CustomerProfile { get; set; }
}
