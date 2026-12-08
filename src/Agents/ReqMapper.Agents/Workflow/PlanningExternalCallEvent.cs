using Microsoft.Agents.AI.Workflows;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Abstractions.Streaming;

namespace ReqMapper.Agents.Workflow;

/// <summary>An agent made an external tool call during a step. The facade maps it to an <c>ExternalToolCalled</c> update.</summary>
/// <param name="stage">The step the agent works in.</param>
/// <param name="update">The call, in its latest state.</param>
internal sealed class PlanningExternalCallEvent(PlanningStage stage, ExternalToolCallUpdate update) : WorkflowEvent(data: null)
{
    public PlanningStage Stage { get; } = stage;

    public ExternalToolCallUpdate Update { get; } = update;
}
