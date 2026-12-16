using System.Diagnostics;
using Microsoft.Agents.AI.Workflows;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Agents;

namespace PlanForge.Agents.Workflow.Executors;

/// <summary>
/// Keeps an expected failure and offers the host a retry through the retry port, which pauses the run. When the host
/// accepts, only the failed step runs again: the scope check goes back to the Intake Checker, the failed chunks go back to the batcher, the digest goes back to the
/// Solution Architect, or the task input goes back to the Task Decomposer.
/// </summary>
/// <remarks>
/// The failure is saved in the checkpoint, so a retry in a new process still knows what to send again.
/// </remarks>
internal sealed class RunFailure(ActivityContext traceParent) : Executor(PlanningTopology.FailureId)
{
    private const string StateKey = "failure";

    private RunFailureRequest? _pending;

    protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder) =>
        protocolBuilder
            .ConfigureRoutes(routes => routes
                .AddHandler<RunFailureRequest>(OfferRetryAsync)
                .AddHandler<RetryAccepted>(RetryAsync))
            .SendsMessage<RetryOffer>()
            .SendsMessage<ChunkBatchRequest>()
            .SendsMessage<RequirementsDigest>()
            .SendsMessage<TaskBreakdownRequest>()
            .SendsMessage<IntakeCheckRequest>();

    protected override async ValueTask OnCheckpointingAsync(IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        if (_pending is not null)
        {
            await context.QueueStateUpdateAsync(StateKey, _pending, cancellationToken);
        }
    }

    protected override async ValueTask OnCheckpointRestoredAsync(IWorkflowContext context, CancellationToken cancellationToken = default) =>
        _pending = await context.ReadStateAsync<RunFailureRequest>(StateKey, cancellationToken);

    private async ValueTask OfferRetryAsync(RunFailureRequest message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        using Activity? stage = AgentTelemetry.StartStage(message.Stage, agentName: null, Id, traceParent);

        _pending = message;
        await context.SendMessageAsync(new RetryOffer(message.Stage, message.Code, message.Message), targetId: null, cancellationToken);
    }

    private async ValueTask RetryAsync(RetryAccepted message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        RunFailureRequest failure = _pending ?? throw new InvalidOperationException("There is no failure to retry.");
        using Activity? stage = AgentTelemetry.StartStage(failure.Stage, agentName: null, Id, traceParent);

        object again = failure.IntakeCheck is { } intakeCheck
            ? intakeCheck
            : failure.TaskInput is { } taskInput
                ? taskInput
                : failure.Digest is { } digest
                    ? digest
                    : failure.Batch ?? throw new InvalidOperationException("The failure names nothing to retry.");
        _pending = null;
        await context.SendMessageAsync(again, targetId: null, cancellationToken);
    }
}
