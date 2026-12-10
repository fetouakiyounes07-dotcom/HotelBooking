using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Email;
using HotelBooking.Infrastructure.Persistence;

namespace HotelBooking.Infrastructure.Email;

public sealed class OutboxWriter : IOutboxWriter
{
    private readonly HotelDbContext _db;
    private readonly TimeProvider _timeProvider;

    public OutboxWriter(HotelDbContext db, TimeProvider timeProvider)
    {
        _db = db;
        _timeProvider = timeProvider;
    }

    public void Add(EmailJob job)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        _db.OutboxMessages.Add(new OutboxMessage
        {
            Kind = job.Kind,
            EntityId = job.EntityId,
            Status = OutboxStatus.Pending,
            Attempts = 0,
            CreatedAtUtc = now,
            NextAttemptAtUtc = now
        });
    }
}
