using PlanForge.Agents.Abstractions.ExternalTools;

namespace PlanForge.Agents.Tests.TestDoubles;

/// <summary>A host's external tool source with no server: hands out a set it was given and records how it was used.</summary>
internal sealed class FakeExternalToolSource(IReadOnlyList<ExternalTool>? tools = null, IReadOnlyList<string>? unavailableSources = null) : IExternalToolSource
{
    private int _disposed;

    public List<string> AskedFor { get; } = [];

    /// <summary>How many sets were disposed.</summary>
    public int Disposed => Volatile.Read(ref _disposed);

    public Task<ExternalToolSet> GetToolsAsync(string agentName, CancellationToken cancellationToken)
    {
        AskedFor.Add(agentName);

        return Task.FromResult(new ExternalToolSet(
            tools ?? [],
            unavailableSources ?? [],
            () =>
            {
                Interlocked.Increment(ref _disposed);

                return ValueTask.CompletedTask;
            }));
    }
}
