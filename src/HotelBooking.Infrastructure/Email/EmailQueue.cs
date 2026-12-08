using System.Threading.Channels;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Email;

namespace HotelBooking.Infrastructure.Email;

/// <summary>
/// File bornée (singleton) des e-mails à envoyer : type de message et identifiant uniquement.
/// L'écriture ne bloque jamais l'appelant (requête HTTP ou écran du back-office) : si la file est pleine, TryEnqueue renvoie false.
/// </summary>
public sealed class EmailQueue : IEmailQueue
{
    public const int Capacity = 100;

    private readonly Channel<EmailJob> _channel = Channel.CreateBounded<EmailJob>(new BoundedChannelOptions(Capacity)
    {
        FullMode = BoundedChannelFullMode.Wait, // avec TryWrite : refus immédiat quand la file est pleine
        SingleReader = true,
        SingleWriter = false
    });

    public bool TryEnqueue(EmailJob job) => _channel.Writer.TryWrite(job);

    public ChannelReader<EmailJob> Reader => _channel.Reader;
}
