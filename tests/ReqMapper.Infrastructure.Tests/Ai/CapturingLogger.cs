using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace ReqMapper.Infrastructure.Tests.Ai;

/// <summary>One log entry as written: level and the formatted message.</summary>
internal sealed record LogEntry(LogLevel Level, string Message);

/// <summary>Keeps every log entry so a test can assert what was (and was not) logged.</summary>
internal sealed class CapturingLogger<T> : ILogger<T>
{
    private readonly ConcurrentQueue<LogEntry> _entries = new();

    public IReadOnlyCollection<LogEntry> Entries => _entries;

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);

        _entries.Enqueue(new LogEntry(logLevel, formatter(state, exception)));
    }
}
