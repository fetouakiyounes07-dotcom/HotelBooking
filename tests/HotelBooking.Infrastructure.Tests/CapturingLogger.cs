using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>Entrée de journal capturée : niveau, message rendu et propriétés structurées.</summary>
public sealed record CapturedLog(LogLevel Level, string Message, IReadOnlyDictionary<string, object?> Properties);

/// <summary>Journal qui garde les entrées, pour vérifier leur contenu (identifiants seulement).</summary>
public sealed class CapturingLogger<T> : ILogger<T>
{
    private readonly ConcurrentQueue<CapturedLog> _entries = new();

    public IReadOnlyList<CapturedLog> Entries => _entries.ToArray();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        var properties = state is IEnumerable<KeyValuePair<string, object?>> pairs
            ? pairs.ToDictionary(p => p.Key, p => p.Value)
            : new Dictionary<string, object?>();
        _entries.Enqueue(new CapturedLog(logLevel, formatter(state, exception), properties));
    }
}
