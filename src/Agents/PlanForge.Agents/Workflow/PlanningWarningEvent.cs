using Microsoft.Agents.AI.Workflows;
using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Workflow;

/// <summary>A step ran with a limitation. The facade maps it to a <c>StepWarning</c> update.</summary>
/// <param name="stage">The step.</param>
/// <param name="agentName">The agent that ran with the limitation.</param>
/// <param name="code">What the limitation is.</param>
internal sealed class PlanningWarningEvent(PlanningStage stage, string agentName, WarningCode code) : WorkflowEvent(data: null)
{
    public PlanningStage Stage { get; } = stage;

    public string AgentName { get; } = agentName;

    public WarningCode Code { get; } = code;
}
