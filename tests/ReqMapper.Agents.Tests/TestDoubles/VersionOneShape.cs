using Microsoft.Agents.AI.Workflows;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Workflow;
using MafWorkflow = Microsoft.Agents.AI.Workflows.Workflow;

namespace ReqMapper.Agents.Tests.TestDoubles;

/// <summary>
/// Saves a checkpoint of a workflow whose shape is not the planning workflow's, standing in for a run saved by an
/// older version of the library. The planning workflow must refuse to restore it.
/// </summary>
internal static class VersionOneShape
{
    public static async Task SaveCheckpointAsync(IPlanningCheckpointStore port, PlanningRunId runId, CancellationToken cancellationToken)
    {
        MafWorkflow old = new WorkflowBuilder(new OldStart()).Build();
        CheckpointManager manager = CheckpointManager.CreateJson(new PortCheckpointStore(port, TimeProvider.System, cancellationToken));

        await using StreamingRun run = await InProcessExecution.RunStreamingAsync(old, "go", manager, PortCheckpointStore.SessionOf(runId), cancellationToken);
        await foreach (WorkflowEvent _ in run.WatchStreamAsync(cancellationToken))
        {
        }
    }

    private sealed class OldStart() : Executor<string>("PlanningStart")
    {
        public override ValueTask HandleAsync(string message, IWorkflowContext context, CancellationToken cancellationToken) =>
            ValueTask.CompletedTask;
    }
}
