using System.Runtime.CompilerServices;
using Microsoft.Agents.AI.Workflows;
using MafWorkflow = Microsoft.Agents.AI.Workflows.Workflow;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Agents;

namespace ReqMapper.Agents.Workflow;

/// <summary>
/// The planning workflow as the host sees it. It runs or resumes the workflow with the host's checkpoint store and
/// maps the framework's events to <see cref="PlanningUpdate"/> records; no framework type leaves this class.
/// </summary>
/// <remarks>
/// Expected problems become a final <see cref="RunFailed"/>: no model (<see cref="FailureCode.LlmNotConfigured"/>), a
/// checkpoint of another shape (<see cref="FailureCode.CheckpointNotResumable"/>), an error inside a step
/// (<see cref="FailureCode.Unexpected"/>). Cancellation propagates and leaves the checkpoints for a resume.
/// </remarks>
internal sealed partial class PlanningWorkflowFacade(
    PlanningWorkflowFactory factory,
    AgentChatClientResolver clients,
    IPlanningCheckpointStore checkpoints,
    TimeProvider time,
    ILogger<PlanningWorkflowFacade> logger) : IPlanningWorkflow
{
    public int TopologyVersion => PlanningTopology.Version;

    public async IAsyncEnumerable<PlanningUpdate> StartAsync(StartPlanning request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        IChatClient? client = clients.Resolve(AgentNames.RequirementsAnalyst);
        if (client is null)
        {
            yield return NoModel();
            yield break;
        }

        await foreach (PlanningUpdate update in GuardedAsync(() => OpenStartAsync(request, client, cancellationToken), cancellationToken))
        {
            yield return update;
        }
    }

    public async IAsyncEnumerable<PlanningUpdate> ResumeAfterInterruptionAsync(ResumePlanning request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        IChatClient? client = clients.Resolve(AgentNames.RequirementsAnalyst);
        if (client is null)
        {
            yield return NoModel();
            yield break;
        }

        await foreach (PlanningUpdate update in GuardedAsync(() => OpenResumeAsync(request, client, cancellationToken), cancellationToken))
        {
            yield return update;
        }
    }

    private async ValueTask<StreamingRun> OpenStartAsync(StartPlanning request, IChatClient client, CancellationToken cancellationToken)
    {
        MafWorkflow workflow = factory.Create(request.MapParallelism, client);

        return await InProcessExecution.RunStreamingAsync(
            workflow, request, ManagerFor(cancellationToken), PortCheckpointStore.SessionOf(request.RunId), cancellationToken);
    }

    private async ValueTask<StreamingRun> OpenResumeAsync(ResumePlanning request, IChatClient client, CancellationToken cancellationToken)
    {
        MafWorkflow workflow = factory.Create(request.MapParallelism, client);
        CheckpointManager manager = ManagerFor(cancellationToken);

        CheckpointInfo latest = await manager.GetLatestCheckpointAsync(PortCheckpointStore.SessionOf(request.RunId), cancellationToken)
            ?? throw new InvalidDataException("The run has no checkpoint to resume from.");

        return await InProcessExecution.ResumeStreamingAsync(workflow, latest, manager, cancellationToken);
    }

    private CheckpointManager ManagerFor(CancellationToken cancellationToken) =>
        CheckpointManager.CreateJson(new PortCheckpointStore(checkpoints, time, cancellationToken), PlanningJsonContext.CheckpointOptions);

    /// <summary>
    /// Opens the run and streams its updates. An exception while opening or reading becomes the last update, because an
    /// iterator cannot yield from inside a <c>try</c> that has a <c>catch</c>: the enumerator is driven by hand.
    /// </summary>
    private async IAsyncEnumerable<PlanningUpdate> GuardedAsync(
        Func<ValueTask<StreamingRun>> open, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using IAsyncEnumerator<PlanningUpdate> updates = StreamAsync(open, cancellationToken).GetAsyncEnumerator(cancellationToken);

        while (true)
        {
            PlanningUpdate? current = null;
            RunFailed? failure = null;
            try
            {
                current = await updates.MoveNextAsync() ? updates.Current : null;
            }
            catch (InvalidDataException exception)
            {
                LogNotResumable(exception);
                failure = new RunFailed(PlanningStage.Analysing, FailureCode.CheckpointNotResumable, "The saved run cannot continue because the workflow has changed. Start a new run.");
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogUnexpected(exception);
                failure = new RunFailed(PlanningStage.Analysing, FailureCode.Unexpected, "Planning stopped because of an unexpected error.");
            }

            if (failure is not null)
            {
                yield return failure;
                yield break;
            }

            if (current is null)
            {
                yield break;
            }

            yield return current;
            if (current is RunFailed or RequirementsAnalysed)
            {
                yield break;
            }
        }
    }

    private static async IAsyncEnumerable<PlanningUpdate> StreamAsync(Func<ValueTask<StreamingRun>> open, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using StreamingRun run = await open();
        bool finished = false;

        await foreach (WorkflowEvent workflowEvent in run.WatchStreamAsync(blockOnPendingRequest: true, cancellationToken))
        {
            PlanningUpdate? update = Map(workflowEvent);
            if (update is null)
            {
                continue;
            }

            yield return update;
            finished = update is RunFailed or RequirementsAnalysed;
            if (finished)
            {
                yield break;
            }
        }

        // The framework ends the stream quietly when the token is cancelled; a cancelled run is not a finished one.
        cancellationToken.ThrowIfCancellationRequested();
        if (!finished)
        {
            throw new InvalidOperationException("The workflow ended without a result.");
        }
    }

    private static PlanningUpdate? Map(WorkflowEvent workflowEvent) => workflowEvent switch
    {
        PlanningProgressEvent progress => new StageProgressed(PlanningStage.Analysing, AgentNames.RequirementsAnalyst, progress.Done, progress.Total),
        WorkflowOutputEvent output when output.Is<RequirementsDigest>(out RequirementsDigest? digest) => new RequirementsAnalysed(digest),
        WorkflowOutputEvent output when output.Is<RunFailed>(out RunFailed? failed) => failed,
        WorkflowErrorEvent error when CancellationIn(error.Exception) is { } cancelled => throw new OperationCanceledException(cancelled.Message, cancelled),
        WorkflowErrorEvent error => throw new InvalidOperationException("A workflow step failed.", error.Exception),
        _ => null,
    };

    /// <summary>The framework wraps a step's exception (reflection invocation), so the cancellation is looked for in the chain.</summary>
    private static OperationCanceledException? CancellationIn(Exception? exception) =>
        exception switch
        {
            null => null,
            OperationCanceledException cancelled => cancelled,
            _ => CancellationIn(exception.InnerException),
        };

    private static RunFailed NoModel() =>
        new(PlanningStage.Analysing, FailureCode.LlmNotConfigured, "No model is configured for the Requirements Analyst.");

    [LoggerMessage(Level = LogLevel.Warning, Message = "A checkpoint cannot be resumed on the current workflow shape.")]
    private partial void LogNotResumable(Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The planning workflow failed unexpectedly.")]
    private partial void LogUnexpected(Exception exception);
}
