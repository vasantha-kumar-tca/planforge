using Microsoft.Agents.AI.Workflows;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Abstractions.Streaming;

namespace ReqMapper.Agents.Workflow;

/// <summary>An agent wrote a line of draft text during a step. The facade maps it to an <c>AgentTextWritten</c> update.</summary>
/// <param name="stage">The step the agent works in.</param>
/// <param name="update">The line, as written so far.</param>
internal sealed class AgentTextEvent(PlanningStage stage, AgentTextUpdate update) : WorkflowEvent(data: null)
{
    public PlanningStage Stage { get; } = stage;

    public AgentTextUpdate Update { get; } = update;
}
