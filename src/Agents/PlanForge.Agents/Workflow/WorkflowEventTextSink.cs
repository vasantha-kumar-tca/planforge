using Microsoft.Agents.AI.Workflows;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Abstractions.Streaming;

namespace PlanForge.Agents.Workflow;

/// <summary>
/// The sink of an executor: it adds each draft line to the run's event stream as an <see cref="AgentTextEvent"/>, which the
/// watcher sees while the executor is still working.
/// </summary>
internal sealed class WorkflowEventTextSink(IWorkflowContext context, PlanningStage stage) : IAgentTextSink
{
    public ValueTask WriteAsync(AgentTextUpdate update, CancellationToken cancellationToken) =>
        context.AddEventAsync(new AgentTextEvent(stage, update), cancellationToken);
}
