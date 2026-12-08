using Microsoft.Agents.AI.Workflows;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Abstractions.Streaming;

namespace ReqMapper.Agents.Workflow;

/// <summary>
/// The call sink of an executor: it adds each external call report to the run's event stream as a
/// <see cref="PlanningExternalCallEvent"/>, which the watcher sees while the executor is still working.
/// </summary>
internal sealed class WorkflowEventCallSink(IWorkflowContext context, PlanningStage stage) : IExternalToolCallSink
{
    public ValueTask CallReportedAsync(ExternalToolCallUpdate update, CancellationToken cancellationToken) =>
        context.AddEventAsync(new PlanningExternalCallEvent(stage, update), cancellationToken);
}
