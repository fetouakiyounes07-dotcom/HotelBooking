using HotelBooking.Domain.Enums;

namespace HotelBooking.Wpf.Session;

/// <summary>Membre du personnel connecté : identifiant (seul élément journalisé), nom affiché et rôle.</summary>
public sealed record StaffUser(int UserId, string DisplayName, UserRole Role);

/// <summary>Session du back-office : le compte du personnel connecté, s'il y en a un.</summary>
public interface IStaffSession
{
    StaffUser? Current { get; }

    void SignIn(StaffUser user);

    void SignOut();
}

/// <summary>Session en mémoire (singleton), perdue à la fermeture de l'application.</summary>
public sealed class StaffSession : IStaffSession
{
    public StaffUser? Current { get; private set; }

    public void SignIn(StaffUser user) => Current = user ?? throw new ArgumentNullException(nameof(user));

    public void SignOut() => Current = null;
}
