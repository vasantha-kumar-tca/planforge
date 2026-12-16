using Microsoft.Agents.AI.Workflows;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Abstractions.Streaming;

namespace PlanForge.Agents.Workflow;

/// <summary>An agent made an external tool call during a step. The facade maps it to an <c>ExternalToolCalled</c> update.</summary>
/// <param name="stage">The step the agent works in.</param>
/// <param name="update">The call, in its latest state.</param>
internal sealed class PlanningExternalCallEvent(PlanningStage stage, ExternalToolCallUpdate update) : WorkflowEvent(data: null)
{
    public PlanningStage Stage { get; } = stage;

    public ExternalToolCallUpdate Update { get; } = update;
}
