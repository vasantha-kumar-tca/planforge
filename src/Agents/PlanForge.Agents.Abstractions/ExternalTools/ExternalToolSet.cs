namespace PlanForge.Agents.Abstractions.ExternalTools;

/// <summary>
/// The external tools for one agent step, with the sources that were unavailable. Disposing it releases whatever the host
/// opened for the step, such as a session.
/// </summary>
public sealed class ExternalToolSet : IAsyncDisposable
{
    private readonly Func<ValueTask>? _dispose;
    private int _disposed;

    /// <summary>Creates a set.</summary>
    /// <param name="tools">The tools to give the agent.</param>
    /// <param name="unavailableSources">The names of the sources that are configured for the agent but could not be reached.</param>
    /// <param name="dispose">Releases what the host opened for the step. Called at most once.</param>
    public ExternalToolSet(IReadOnlyList<ExternalTool> tools, IReadOnlyList<string> unavailableSources, Func<ValueTask>? dispose = null)
    {
        ArgumentNullException.ThrowIfNull(tools);
        ArgumentNullException.ThrowIfNull(unavailableSources);

        Tools = tools;
        UnavailableSources = unavailableSources;
        _dispose = dispose;
    }

    /// <summary>A set with no tools and no unavailable source.</summary>
    public static ExternalToolSet Empty { get; } = new([], []);

    /// <summary>The tools to give the agent.</summary>
    public IReadOnlyList<ExternalTool> Tools { get; }

    /// <summary>The names of the sources that could not be reached for this step.</summary>
    public IReadOnlyList<string> UnavailableSources { get; }

    /// <inheritdoc />
    public ValueTask DisposeAsync() =>
        _dispose is not null && Interlocked.Exchange(ref _disposed, 1) == 0 ? _dispose() : ValueTask.CompletedTask;
}
