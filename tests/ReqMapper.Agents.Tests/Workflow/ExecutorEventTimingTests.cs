using Microsoft.Agents.AI.Workflows;
using MafWorkflow = Microsoft.Agents.AI.Workflows.Workflow;

namespace ReqMapper.Agents.Tests.Workflow;

/// <summary>
/// Proves a fact the streamed agent text depends on: an event an executor adds with <c>AddEventAsync</c> reaches the
/// run's watcher while that executor is still running, not only when its superstep ends.
/// </summary>
public sealed class ExecutorEventTimingTests
{
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task An_event_added_inside_a_running_executor_reaches_the_watcher_before_the_executor_ends()
    {
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(_patience);
        TaskCompletionSource watcherSawEvent = new(TaskCreationOptions.RunContinuationsAsynchronously);
        SlowExecutor executor = new(watcherSawEvent.Task);
        MafWorkflow workflow = new WorkflowBuilder(executor).WithOutputFrom(executor).Build();

        await using StreamingRun run = await InProcessExecution.RunStreamingAsync(workflow, "go", CheckpointManager.CreateInMemory(), sessionId: null, timeout.Token);

        bool sawEventWhileRunning = false;
        await foreach (WorkflowEvent workflowEvent in run.WatchStreamAsync(blockOnPendingRequest: false, timeout.Token))
        {
            if (workflowEvent is ProbeEvent)
            {
                sawEventWhileRunning = !executor.Finished;
                watcherSawEvent.TrySetResult();
            }
        }

        sawEventWhileRunning.ShouldBeTrue();
        executor.Finished.ShouldBeTrue();
    }

    private sealed class ProbeEvent() : WorkflowEvent(data: null);

    /// <summary>Adds an event, then waits until the watcher has seen it. If events only arrive at the end of the step, it times out.</summary>
    private sealed class SlowExecutor(Task watcherSawEvent) : Executor<string>("probe")
    {
        public bool Finished { get; private set; }

        public override async ValueTask HandleAsync(string message, IWorkflowContext context, CancellationToken cancellationToken)
        {
            await context.AddEventAsync(new ProbeEvent(), cancellationToken);
            await watcherSawEvent.WaitAsync(cancellationToken);
            Finished = true;
        }
    }
}
