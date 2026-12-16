using Microsoft.Extensions.AI;
using PlanForge.Application.Contracts.Models.Integrations;

namespace PlanForge.Infrastructure.Agents.ExternalTools;

/// <summary>
/// One open connection to an MCP server for one agent step, with every tool the server offers. A server that
/// could not be reached is <see cref="Unavailable"/>, which is an expected outcome and not an exception.
/// </summary>
internal sealed class McpServerSession : IAsyncDisposable
{
    private readonly Func<ValueTask>? _close;

    public McpServerSession(IReadOnlyList<AIFunction> tools, Func<ValueTask> close)
    {
        ArgumentNullException.ThrowIfNull(tools);
        ArgumentNullException.ThrowIfNull(close);

        Tools = tools;
        _close = close;
        IsAvailable = true;
    }

    private McpServerSession(ExternalToolFailureKind failureKind)
    {
        Tools = [];
        FailureKind = failureKind;
    }

    /// <summary>The session of a server that could not be reached for no known reason.</summary>
    public static McpServerSession Unavailable { get; } = new(ExternalToolFailureKind.Other);

    /// <summary>Why the server could not be reached, or null when it could.</summary>
    public ExternalToolFailureKind? FailureKind { get; }

    /// <summary>The session of a server that could not be reached, with the kind of failure.</summary>
    public static McpServerSession UnavailableBecause(ExternalToolFailureKind failureKind) => new(failureKind);

    public bool IsAvailable { get; }

    /// <summary>Every tool the server offers, before the per-agent allow-list is applied.</summary>
    public IReadOnlyList<AIFunction> Tools { get; }

    public ValueTask DisposeAsync() => _close?.Invoke() ?? ValueTask.CompletedTask;
}
