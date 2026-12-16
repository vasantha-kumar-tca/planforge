using Microsoft.Agents.AI.Workflows;
using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Workflow;

/// <summary>A step of the workflow made progress. The facade maps it to a <c>StageProgressed</c> update.</summary>
/// <param name="stage">The step that made progress.</param>
/// <param name="agentName">The agent at work, or <see langword="null"/> when none is.</param>
/// <param name="done">How many units are finished.</param>
/// <param name="total">How many units there are.</param>
internal sealed class PlanningProgressEvent(PlanningStage stage, string? agentName, int done, int total) : WorkflowEvent(data: null)
{
    public PlanningStage Stage { get; } = stage;

    public string? AgentName { get; } = agentName;

    public int Done { get; } = done;

    public int Total { get; } = total;
}
