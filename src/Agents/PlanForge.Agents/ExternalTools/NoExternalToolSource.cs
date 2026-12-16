using PlanForge.Agents.Abstractions.ExternalTools;

namespace PlanForge.Agents.ExternalTools;

/// <summary>The source used when the host registers none (Null Object): no tools, nothing unavailable.</summary>
internal sealed class NoExternalToolSource : IExternalToolSource
{
    public Task<ExternalToolSet> GetToolsAsync(string agentName, CancellationToken cancellationToken) =>
        Task.FromResult(ExternalToolSet.Empty);
}
