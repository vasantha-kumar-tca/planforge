using PlanForge.Agents.Abstractions.Streaming;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Domain.Planning;

namespace PlanForge.Application.Helpers.ExternalTools;

/// <summary>Maps one reported external call to what a watcher of the run receives, with names people can read.</summary>
public static class ExternalCallMappings
{
    public static ExternalCallResponse ToResponse(PlanningRunId runId, string stage, ExternalToolCallUpdate update)
    {
        ArgumentNullException.ThrowIfNull(update);

        return new ExternalCallResponse(
            runId.Value,
            stage,
            update.AgentName,
            DisplayNameFormatter.Format(update.AgentName),
            update.SourceName,
            DisplayNameFormatter.Format(update.SourceName),
            update.ToolName,
            ExternalToolKindClassifier.Classify(update.ToolName),
            update.CallNumber,
            update.Status.ToString(),
            update.Refusal?.ToString(),
            update.Target);
    }
}
