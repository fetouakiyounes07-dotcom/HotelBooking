using System.Threading.Channels;
using HotelBooking.Application.Abstractions;

namespace HotelBooking.Web.Email;

/// <summary>
/// File bornée (singleton) des réservations dont l'e-mail de confirmation reste à envoyer.
/// L'écriture ne bloque jamais la requête HTTP : si la file est pleine, TryEnqueue renvoie false.
/// </summary>
public sealed class ReservationEmailQueue : IReservationEmailQueue
{
    public const int Capacity = 100;

    private readonly Channel<int> _channel = Channel.CreateBounded<int>(new BoundedChannelOptions(Capacity)
    {
        FullMode = BoundedChannelFullMode.Wait, // avec TryWrite : refus immédiat quand la file est pleine
        SingleReader = true,
        SingleWriter = false
    });

    public bool TryEnqueue(int reservationId) => _channel.Writer.TryWrite(reservationId);

    public ChannelReader<int> Reader => _channel.Reader;
}
