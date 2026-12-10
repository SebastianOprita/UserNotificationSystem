using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace UserNotificationSystem.Tests;

internal sealed record CapturedLog(
    LogLevel Level,
    string Message,
    Exception? Exception);

internal sealed class CapturingLogger<T> : ILogger<T>
{
    private readonly ConcurrentQueue<CapturedLog> _entries = new();

    public IReadOnlyCollection<CapturedLog> Entries => _entries.ToArray();

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull =>
        null;

    public bool IsEnabled(LogLevel logLevel) => true;

    void ILogger.Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        _entries.Enqueue(new CapturedLog(logLevel, formatter(state, exception), exception));
    }
}


