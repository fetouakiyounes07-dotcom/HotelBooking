using System.Data;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Email;
using HotelBooking.Application.Spa;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Infrastructure.Spa;

/// <summary>
/// Confirmation ou refus d'une demande de soin par le personnel. Le changement de statut se fait dans une
/// transaction, par une mise à jour conditionnelle (WHERE Status = statut lu) : si deux décisions se croisent,
/// une seule l'emporte, l'autre est refusée. L'e-mail n'est mis en file qu'après la validation de la transaction.
/// Logs : identifiants uniquement, jamais le motif de refus.
/// </summary>
public sealed class SpaRequestDecisionService : ISpaRequestDecisionService
{
    private readonly HotelDbContext _db;
    private readonly IEmailQueue _emailQueue;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SpaRequestDecisionService> _logger;

    public SpaRequestDecisionService(
        HotelDbContext db,
        IEmailQueue emailQueue,
        TimeProvider timeProvider,
        ILogger<SpaRequestDecisionService> logger)
    {
        _db = db;
        _emailQueue = emailQueue;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public Task<SpaRequestDecisionResult> ConfirmAsync(
        int requestId,
        int staffUserId,
        CancellationToken cancellationToken = default)
        => DecideAsync(requestId, staffUserId, SpaRequestStatus.Confirmed, reason: null, cancellationToken);

    public Task<SpaRequestDecisionResult> DeclineAsync(
        int requestId,
        int staffUserId,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        var normalized = SpaRequestStatusRules.NormalizeDeclineReason(reason);
        if (!SpaRequestStatusRules.IsValidDeclineReason(normalized))
        {
            _logger.LogInformation(
                "Refus de la demande de soin {SpaBookingRequestId} rejeté : motif trop long", requestId);
            return Task.FromResult(SpaRequestDecisionResult.Failure(SpaRequestDecisionError.ReasonTooLong));
        }

        return DecideAsync(requestId, staffUserId, SpaRequestStatus.Declined, normalized, cancellationToken);
    }

    private async Task<SpaRequestDecisionResult> DecideAsync(
        int requestId,
        int staffUserId,
        SpaRequestStatus target,
        string? reason,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken);

        var staff = await _db.Users.AsNoTracking()
            .Where(u => u.Id == staffUserId)
            .Select(u => new { u.Role, u.IsActive })
            .SingleOrDefaultAsync(cancellationToken);

        if (staff is null || !staff.IsActive || !UserAccountRules.IsStaff(staff.Role))
        {
            _logger.LogWarning(
                "Décision sur la demande de soin {SpaBookingRequestId} refusée : le compte {UserId} n'est pas un compte actif du personnel",
                requestId, staffUserId);
            return SpaRequestDecisionResult.Failure(SpaRequestDecisionError.StaffNotAllowed);
        }

        var current = await _db.SpaBookingRequests.AsNoTracking()
            .Where(r => r.Id == requestId)
            .Select(r => (SpaRequestStatus?)r.Status)
            .SingleOrDefaultAsync(cancellationToken);

        if (current is not { } from)
        {
            return SpaRequestDecisionResult.Failure(SpaRequestDecisionError.RequestNotFound);
        }

        if (!SpaRequestStatusRules.CanTransition(from, target, SpaRequestActor.Staff))
        {
            _logger.LogInformation(
                "Demande de soin {SpaBookingRequestId} : transition {FromStatus} vers {ToStatus} refusée",
                requestId, from, target);
            return SpaRequestDecisionResult.Failure(SpaRequestDecisionError.TransitionNotAllowed);
        }

        var decidedAtUtc = _timeProvider.GetUtcNow().UtcDateTime;

        // Mise à jour conditionnelle : aucune ligne modifiée si le statut a changé depuis la lecture.
        var updated = await _db.SpaBookingRequests
            .Where(r => r.Id == requestId && r.Status == from)
            .ExecuteUpdateAsync(setters => setters
                    .SetProperty(r => r.Status, target)
                    .SetProperty(r => r.DecidedByUserId, staffUserId)
                    .SetProperty(r => r.DecidedAtUtc, decidedAtUtc)
                    .SetProperty(r => r.DeclineReason, reason),
                cancellationToken);

        if (updated != 1)
        {
            _logger.LogInformation(
                "Demande de soin {SpaBookingRequestId} : statut modifié entre-temps, décision {ToStatus} non appliquée",
                requestId, target);
            return SpaRequestDecisionResult.Failure(SpaRequestDecisionError.TransitionNotAllowed);
        }

        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Demande de soin {SpaBookingRequestId} passée de {FromStatus} à {ToStatus} par le compte {UserId}",
            requestId, from, target, staffUserId);

        var job = target == SpaRequestStatus.Confirmed
            ? EmailJob.SpaRequestConfirmed(requestId)
            : EmailJob.SpaRequestDeclined(requestId);

        if (!_emailQueue.TryEnqueue(job))
        {
            _logger.LogWarning(
                "File des e-mails pleine : pas d'e-mail ({EmailJobKind}) pour la demande de soin {SpaBookingRequestId}",
                job.Kind, requestId);
        }

        return SpaRequestDecisionResult.Success(target, decidedAtUtc);
    }
}
