using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Common;
using HotelBooking.Application.Spa;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Infrastructure.Spa;

/// <summary>
/// Demandes de soin. Une demande n'occupe aucun créneau (le spa la confirme ensuite) :
/// pas de contrôle de disponibilité, donc pas de transaction Serializable.
/// Logs : identifiants uniquement, jamais les précisions saisies par le client.
/// </summary>
public sealed class SpaBookingRequestRepository : ISpaBookingRequestRepository
{
    private readonly HotelDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SpaBookingRequestRepository> _logger;

    public SpaBookingRequestRepository(
        HotelDbContext db,
        TimeProvider timeProvider,
        ILogger<SpaBookingRequestRepository> logger)
    {
        _db = db;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<CreateSpaBookingRequestResult> CreateAsync(
        CreateSpaBookingRequest request,
        DateOnly today,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!SpaBookingRules.IsNotInPast(request.RequestedDate, today))
        {
            return CreateSpaBookingRequestResult.Failure(SpaBookingRequestError.DateInPast);
        }

        if (!SpaBookingRules.IsWithinOpeningHours(request.RequestedTime))
        {
            return CreateSpaBookingRequestResult.Failure(SpaBookingRequestError.OutsideOpeningHours);
        }

        var notes = SpaBookingRules.NormalizeNotes(request.Notes);
        if (!SpaBookingRules.IsValidNotes(notes))
        {
            return CreateSpaBookingRequestResult.Failure(SpaBookingRequestError.NotesTooLong);
        }

        var service = await _db.SpaServices.AsNoTracking()
            .Include(s => s.Category)
            .SingleOrDefaultAsync(s => s.Id == request.SpaServiceId, cancellationToken);

        if (service is null)
        {
            return CreateSpaBookingRequestResult.Failure(SpaBookingRequestError.ServiceNotFound);
        }

        if (!SpaBookingRules.CanBeRequested(service))
        {
            return CreateSpaBookingRequestResult.Failure(SpaBookingRequestError.ServiceInactive);
        }

        if (!await _db.Customers.AnyAsync(c => c.Id == request.CustomerId, cancellationToken))
        {
            return CreateSpaBookingRequestResult.Failure(SpaBookingRequestError.CustomerNotFound);
        }

        var entity = new SpaBookingRequest
        {
            CustomerId = request.CustomerId,
            SpaServiceId = service.Id,
            RequestedDate = request.RequestedDate,
            // Précision à la minute : les secondes éventuelles sont ignorées.
            RequestedTime = new TimeOnly(request.RequestedTime.Hour, request.RequestedTime.Minute),
            Notes = notes,
            Status = SpaRequestStatus.Pending,
            CreatedAtUtc = _timeProvider.GetUtcNow().UtcDateTime
        };

        _db.SpaBookingRequests.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Demande de soin {SpaBookingRequestId} enregistrée : prestation {SpaServiceId} le {RequestedDate} à {RequestedTime}",
            entity.Id, entity.SpaServiceId, entity.RequestedDate, entity.RequestedTime);

        return CreateSpaBookingRequestResult.Success(new SpaBookingRequestDto(
            entity.Id,
            service.Id,
            service.Name,
            service.Category.Name,
            service.DurationMinutes,
            entity.RequestedDate,
            entity.RequestedTime,
            entity.Notes,
            entity.Status,
            entity.CreatedAtUtc,
            entity.DecidedAtUtc));
    }

    public Task<PagedResult<SpaBookingRequestDto>> GetByCustomerAsync(
        int customerId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
        => _db.SpaBookingRequests.AsNoTracking()
            .Where(r => r.CustomerId == customerId)
            .OrderByDescending(r => r.RequestedDate)
            .ThenByDescending(r => r.RequestedTime)
            .ThenByDescending(r => r.Id)
            .Select(r => new SpaBookingRequestDto(
                r.Id,
                r.SpaServiceId,
                r.SpaService.Name,
                r.SpaService.Category.Name,
                r.SpaService.DurationMinutes,
                r.RequestedDate,
                r.RequestedTime,
                r.Notes,
                r.Status,
                r.CreatedAtUtc,
                r.DecidedAtUtc))
            .ToPagedResultAsync(page, pageSize, cancellationToken);

    public Task<PagedResult<PendingSpaRequestDto>> GetPendingAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
        => _db.SpaBookingRequests.AsNoTracking()
            .Where(r => r.Status == SpaRequestStatus.Pending)
            .OrderBy(r => r.RequestedDate)
            .ThenBy(r => r.RequestedTime)
            .ThenBy(r => r.Id)
            .Select(r => new PendingSpaRequestDto(
                r.Id,
                r.RequestedDate,
                r.RequestedTime,
                r.CustomerId,
                r.Customer.FirstName + " " + r.Customer.LastName,
                r.SpaService.Name,
                r.SpaService.DurationMinutes,
                r.Notes))
            .ToPagedResultAsync(page, pageSize, cancellationToken);
}
