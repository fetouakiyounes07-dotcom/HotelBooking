using System.Diagnostics.CodeAnalysis;
using HotelBooking.Domain.Enums;

namespace HotelBooking.Application.Spa;

public sealed class SpaRequestDecisionResult
{
    private SpaRequestDecisionResult(SpaRequestStatus? status, DateTime? decidedAtUtc, SpaRequestDecisionError? error)
    {
        Status = status;
        DecidedAtUtc = decidedAtUtc;
        Error = error;
    }

    /// <summary>Nouveau statut (Confirmed ou Declined). Null en cas d'échec.</summary>
    public SpaRequestStatus? Status { get; }

    /// <summary>Date de la décision (UTC). Null en cas d'échec.</summary>
    public DateTime? DecidedAtUtc { get; }

    /// <summary>Motif de l'échec. Null en cas de succès.</summary>
    public SpaRequestDecisionError? Error { get; }

    [MemberNotNullWhen(true, nameof(Status), nameof(DecidedAtUtc))]
    [MemberNotNullWhen(false, nameof(Error))]
    public bool Succeeded => Error is null;

    public static SpaRequestDecisionResult Success(SpaRequestStatus status, DateTime decidedAtUtc)
        => new(status, decidedAtUtc, null);

    public static SpaRequestDecisionResult Failure(SpaRequestDecisionError error) => new(null, null, error);
}
