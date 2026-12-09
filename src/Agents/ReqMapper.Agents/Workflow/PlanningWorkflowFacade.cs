using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Agents;
using MafWorkflow = Microsoft.Agents.AI.Workflows.Workflow;

namespace ReqMapper.Agents.Workflow;

/// <summary>
/// The planning workflow as the host sees it. It runs or resumes the workflow with the host's checkpoint store and
/// maps the framework's events to <see cref="PlanningUpdate"/> records; no framework type leaves this class.
/// </summary>
/// <remarks>
/// A run pauses at the blueprint review (<see cref="BlueprintAwaitingReview"/>), ends with the plan (<see cref="PlanProposed"/>) or with a request for clarification (<see cref="ClarificationRequested"/>) and pauses when a step failed
/// (<see cref="RunFailed"/>, which a retry can continue). Expected problems become a final <see cref="RunFailed"/>: no
/// model (<see cref="FailureCode.LlmNotConfigured"/>), a checkpoint of another shape or one
/// with nothing pending to answer (<see cref="FailureCode.CheckpointNotResumable"/>), an error inside a step (<see cref="FailureCode.Unexpected"/>).
/// Cancellation propagates and leaves the checkpoints for a resume.
/// </remarks>
internal sealed partial class PlanningWorkflowFacade(
    PlanningWorkflowFactory factory,
    AgentChatClientResolver clients,
    IPlanningCheckpointStore checkpoints,
    TimeProvider time,
    ILogger<PlanningWorkflowFacade> logger) : IPlanningWorkflow
{
    public int TopologyVersion => PlanningTopology.Version;

    public IAsyncEnumerable<PlanningUpdate> StartAsync(StartPlanning request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return RunAsync(
            (workflow, token) => InProcessExecution.RunStreamingAsync(
                workflow, request, ManagerFor(token), PortCheckpointStore.SessionOf(request.RunId), token),
            request.MapParallelism,
            answer: null,
            cancellationToken);
    }

    public IAsyncEnumerable<PlanningUpdate> ResumeAfterInterruptionAsync(ResumePlanning request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return RunAsync(
            (workflow, token) => ResumeAsync(workflow, request, token), request.MapParallelism, answer: null, cancellationToken);
    }

    public IAsyncEnumerable<PlanningUpdate> ResumeWithBlueprintDecisionAsync(ResumePlanning request, BlueprintDecision decision, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(decision);

        return RunAsync(
            (workflow, token) => ResumeAsync(workflow, request, token),
            request.MapParallelism,
            pending => pending.PortInfo.PortId == PlanningTopology.ReviewPortId
                ? pending.CreateResponse(decision)
                : throw new InvalidDataException("The run is not waiting for a blueprint decision."),
            cancellationToken);
    }

    public IAsyncEnumerable<PlanningUpdate> RetryFailedRunAsync(ResumePlanning request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return RunAsync(
            (workflow, token) => ResumeAsync(workflow, request, token),
            request.MapParallelism,
            pending => pending.PortInfo.PortId == PlanningTopology.RetryPortId ? pending.CreateResponse(new RetryAccepted()) : null,
            cancellationToken);
    }

    private async IAsyncEnumerable<PlanningUpdate> RunAsync(
        Func<MafWorkflow, CancellationToken, ValueTask<StreamingRun>> open,
        int parallelism,
        Func<ExternalRequest, ExternalResponse?>? answer,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        IChatClient? intake = clients.Resolve(AgentNames.IntakeChecker);
        if (intake is null)
        {
            yield return NoModel(PlanningStage.CheckingScope, AgentNames.IntakeChecker);
            yield break;
        }

        IChatClient? analyst = clients.Resolve(AgentNames.RequirementsAnalyst);
        if (analyst is null)
        {
            yield return NoModel(PlanningStage.Analysing, AgentNames.RequirementsAnalyst);
            yield break;
        }

        IChatClient? architect = clients.Resolve(AgentNames.SolutionArchitect);
        if (architect is null)
        {
            yield return NoModel(PlanningStage.DesigningBlueprint, AgentNames.SolutionArchitect);
            yield break;
        }

        IChatClient? decomposer = clients.Resolve(AgentNames.TaskDecomposer);
        if (decomposer is null)
        {
            yield return NoModel(PlanningStage.DecomposingTasks, AgentNames.TaskDecomposer);
            yield break;
        }

        ValueTask<StreamingRun> Open() => open(factory.Create(parallelism, intake, analyst, architect, decomposer, Activity.Current?.Context ?? default), cancellationToken);

        await foreach (PlanningUpdate update in GuardedAsync(PlanningRunStream.RunAsync(Open, answer, cancellationToken), cancellationToken))
        {
            yield return update;
        }
    }

    private static async ValueTask<StreamingRun> ResumeAsync(MafWorkflow workflow, ResumePlanning request, CheckpointManager manager, CancellationToken cancellationToken)
    {
        CheckpointInfo latest = await manager.GetLatestCheckpointAsync(PortCheckpointStore.SessionOf(request.RunId), cancellationToken)
            ?? throw new InvalidDataException("The run has no checkpoint to resume from.");

        return await InProcessExecution.Lockstep.WithCheckpointing(manager).ResumeStreamingAsync(workflow, latest, cancellationToken);
    }

    private ValueTask<StreamingRun> ResumeAsync(MafWorkflow workflow, ResumePlanning request, CancellationToken cancellationToken) =>
        ResumeAsync(workflow, request, ManagerFor(cancellationToken), cancellationToken);

    private CheckpointManager ManagerFor(CancellationToken cancellationToken) =>
        CheckpointManager.CreateJson(new PortCheckpointStore(checkpoints, time, cancellationToken), PlanningJsonContext.CheckpointOptions);

    /// <summary>
    /// Streams the updates. An exception while opening or reading becomes the last update, because an iterator cannot
    /// yield from inside a <c>try</c> that has a <c>catch</c>: the enumerator is driven by hand. The failure names the
    /// step the run had reached.
    /// </summary>
    private async IAsyncEnumerable<PlanningUpdate> GuardedAsync(
        IAsyncEnumerable<PlanningUpdate> source, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using IAsyncEnumerator<PlanningUpdate> updates = source.GetAsyncEnumerator(cancellationToken);
        PlanningStage stage = PlanningStage.CheckingScope;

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
                failure = new RunFailed(stage, FailureCode.CheckpointNotResumable, "The saved run cannot continue because the workflow has changed. Start a new run.");
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogUnexpected(exception);
                failure = new RunFailed(stage, FailureCode.Unexpected, "Planning stopped because of an unexpected error.");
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

            stage = current is StageProgressed progressed ? progressed.Stage : stage;
            yield return current;
        }
    }

    private static RunFailed NoModel(PlanningStage stage, string agentName) =>
        new(stage, FailureCode.LlmNotConfigured, $"No model is configured for the {agentName} agent.");

    [LoggerMessage(Level = LogLevel.Warning, Message = "A checkpoint cannot be resumed on the current workflow shape.")]
    private partial void LogNotResumable(Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The planning workflow failed unexpectedly.")]
    private partial void LogUnexpected(Exception exception);
}
