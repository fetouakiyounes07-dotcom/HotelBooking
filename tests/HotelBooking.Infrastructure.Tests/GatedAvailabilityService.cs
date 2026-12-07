using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Availability;
using HotelBooking.Application.Common;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// Force l'entrelacement de transactions concurrentes : au premier appel de IsRoomAvailableAsync,
/// signale la barrière puis attend que tous les participants aient fait leur vérification.
/// Les appels suivants (relance après interblocage) ne sont pas retenus.
/// </summary>
public sealed class GatedAvailabilityService : IAvailabilityService
{
    private static readonly TimeSpan GateTimeout = TimeSpan.FromSeconds(10);

    private readonly IAvailabilityService _inner;
    private readonly CountdownEvent _gate;
    private bool _passed;

    public GatedAvailabilityService(IAvailabilityService inner, CountdownEvent gate)
    {
        _inner = inner;
        _gate = gate;
    }

    public async Task<bool> IsRoomAvailableAsync(
        int roomId, DateOnly checkIn, DateOnly checkOut, int? excludeReservationId = null,
        CancellationToken cancellationToken = default)
    {
        var available = await _inner.IsRoomAvailableAsync(roomId, checkIn, checkOut, excludeReservationId, cancellationToken);

        if (!_passed)
        {
            _passed = true;
            _gate.Signal();
            await Task.Run(() => _gate.Wait(GateTimeout, cancellationToken), cancellationToken);
        }

        return available;
    }

    public Task<PagedResult<AvailableRoomDto>> SearchAvailableRoomsAsync(
        AvailabilitySearchQuery query, CancellationToken cancellationToken = default)
        => _inner.SearchAvailableRoomsAsync(query, cancellationToken);
}
