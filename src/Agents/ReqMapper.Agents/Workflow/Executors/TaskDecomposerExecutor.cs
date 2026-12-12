using System.Diagnostics;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Abstractions.Streaming;
using ReqMapper.Agents.Agents;
using ReqMapper.Agents.Agents.TaskDecomposer;
using ReqMapper.Agents.Blueprint;
using ReqMapper.Agents.Tasks;

namespace ReqMapper.Agents.Workflow.Executors;

/// <summary>
/// Asks the Task Decomposer to break the approved blueprint into epics, stories and tasks and has <see cref="PlanHierarchyVerifier"/> check
/// them. A rejected answer gets one repair round that lists what was wrong. Verified tasks, numbered by C#, go to the
/// allocator. When no usable breakdown comes out, the failure step gets the input so a retry runs only this step, with a
/// fresh repair round.
/// </summary>
internal sealed class TaskDecomposerExecutor(
    ActivityContext traceParent,
    IChatClient client,
    TaskDecomposerStep step,
    PoolSkillIndexFactory pools) : Executor<TaskBreakdownRequest>(PlanningTopology.DecomposerId)
{
    /// <summary>The first answer, and one repair round after it.</summary>
    private const int MaxRounds = 2;

    private const int StepCount = 1;

    protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder) =>
        base.ConfigureProtocol(protocolBuilder)
            .SendsMessage<TaskBreakdown>()
            .SendsMessage<RunFailureRequest>();

    public override async ValueTask HandleAsync(TaskBreakdownRequest message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        using Activity? stage = AgentTelemetry.StartStage(PlanningStage.DecomposingTasks, AgentNames.TaskDecomposer, Id, traceParent);

        await context.AddEventAsync(new PlanningProgressEvent(PlanningStage.DecomposingTasks, AgentNames.TaskDecomposer, 0, StepCount), cancellationToken);

        RunContext run = await RunContexts.ReadAsync(context, cancellationToken);
        SkillVocabulary vocabulary = new(message.Blueprint, await pools.CreateAsync(run.EffectiveScope, cancellationToken));
        DecompositionAttempt attempt = await TryDecomposeAsync(
            message, vocabulary, run.Policy, new WorkflowEventTextSink(context, PlanningStage.DecomposingTasks), cancellationToken);

        if (attempt.Tasks is not { } tasks)
        {
            await context.SendMessageAsync(
                new RunFailureRequest(PlanningStage.DecomposingTasks, attempt.Code, attempt.Message, Batch: null, Digest: null, message), targetId: null, cancellationToken);
            return;
        }

        await context.AddEventAsync(new PlanningProgressEvent(PlanningStage.DecomposingTasks, AgentNames.TaskDecomposer, StepCount, StepCount), cancellationToken);
        await context.SendMessageAsync(new TaskBreakdown(message.Blueprint, attempt.Epics, attempt.Stories, tasks), targetId: null, cancellationToken);
    }

    private async Task<DecompositionAttempt> TryDecomposeAsync(
        TaskBreakdownRequest request, SkillVocabulary vocabulary, AllocationPolicy policy, IAgentTextSink textSink, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> errors = [];

        for (int round = 0; round < MaxRounds; round++)
        {
            AgentStepResult<PlanHierarchyProposal> result;
            try
            {
                result = await step.ProposeAsync(client, request.Blueprint, request.Digest, vocabulary, policy, errors, textSink, cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                // Only the caller's own cancellation propagates; a timeout is a failed call.
                // The client chain already tried its fallbacks, so the host decides about a retry.
                return DecompositionAttempt.Unavailable($"The model call failed: {exception.GetType().Name}.");
            }

            if (result.Output is not { } proposal)
            {
                errors = [result.Problem ?? "The answer was unusable."];
                continue;
            }

            PlanHierarchyVerification verification = PlanHierarchyVerifier.Verify(proposal, request.Blueprint, vocabulary, policy);
            if (verification.Tasks is { } tasks)
            {
                return DecompositionAttempt.Success(verification.Epics, verification.Stories, tasks);
            }

            errors = verification.Errors;
        }

        return DecompositionAttempt.Invalid("The Task Decomposer gave no usable epic, story and task breakdown.");
    }

    private sealed record DecompositionAttempt(
        IReadOnlyList<PlanEpic> Epics, IReadOnlyList<PlanStory> Stories, IReadOnlyList<PlanTask>? Tasks, FailureCode Code, string Message)
    {
        public static DecompositionAttempt Success(IReadOnlyList<PlanEpic> epics, IReadOnlyList<PlanStory> stories, IReadOnlyList<PlanTask> tasks) =>
            new(epics, stories, tasks, default, string.Empty);

        public static DecompositionAttempt Invalid(string message) => new([], [], null, FailureCode.TasksInvalid, message);

        public static DecompositionAttempt Unavailable(string message) => new([], [], null, FailureCode.ModelUnavailable, message);
    }
}
