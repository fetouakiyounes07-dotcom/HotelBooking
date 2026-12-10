using HotelBooking.Application.Email;

namespace HotelBooking.Infrastructure.Email;

/// <summary>
/// E-mail en attente d'envoi, écrit dans la même transaction que la réservation qui le déclenche.
/// Ne contient que le type et l'identifiant : le contenu est relu en base au moment de l'envoi.
/// </summary>
public sealed class OutboxMessage
{
    public int Id { get; set; }

    public EmailJobKind Kind { get; set; }

    public int EntityId { get; set; }

    public OutboxStatus Status { get; set; } = OutboxStatus.Pending;

    /// <summary>Nombre d'envois tentés sans succès.</summary>
    public int Attempts { get; set; }

    /// <summary>Prochaine tentative : immédiate à la création, puis reportée après chaque échec.</summary>
    public DateTime NextAttemptAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? SentAtUtc { get; set; }

    /// <summary>Dernière erreur, sans adresse ni contenu : nom du type d'exception ou motif générique.</summary>
    public string? LastError { get; set; }
}

public enum OutboxStatus
{
    Pending,
    Sent,
    Failed
}
