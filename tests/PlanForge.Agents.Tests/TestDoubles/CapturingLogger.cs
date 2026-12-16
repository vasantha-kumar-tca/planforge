using Microsoft.Extensions.Logging;

namespace PlanForge.Agents.Tests.TestDoubles;

/// <summary>Keeps the formatted messages a component logs, so a test can assert that something was reported.</summary>
internal sealed class CapturingLogger<T> : ILogger<T>
{
    public List<string> Messages { get; } = [];

    /// <summary>Every entry with its level, for assertions about what a level may carry.</summary>
    public List<(LogLevel Level, string Message)> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        Record(logLevel, formatter(state, exception));

    private void Record(LogLevel level, string message)
    {
        Messages.Add(message);
        Entries.Add((level, message));
    }
}
