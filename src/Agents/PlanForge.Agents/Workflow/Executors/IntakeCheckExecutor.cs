using System.Diagnostics;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using PlanForge.Agents.Abstractions;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Agents;
using PlanForge.Agents.Agents.IntakeChecker;

namespace PlanForge.Agents.Workflow.Executors;

/// <summary>
/// The first stage after the start step: the Intake Checker proposes whether the documents describe something to
/// build, and <see cref="IntakeVerdictPolicy"/> decides. Something to build hands on to the batcher. Anything else
/// yields an <see cref="IntakeClarification"/> as the workflow's output and ends the run. An answer that stays unusable after the
/// repair attempt fails open: a warning is raised and planning goes on. A failed model call goes to the failure step,
/// so a retry runs only this step.
/// </summary>
internal sealed class IntakeCheckExecutor(
    ActivityContext traceParent,
    IChatClient client,
    IntakeSampleReader sampleReader,
    IntakeCheckerStep step) : Executor<IntakeCheckRequest>(PlanningTopology.IntakeCheckerId)
{
    private const int StepCount = 1;

    protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder) =>
        base.ConfigureProtocol(protocolBuilder)
            .SendsMessage<ChunkBatchRequest>()
            .SendsMessage<RunFailureRequest>()
            .YieldsOutput<IntakeClarification>();

    public override async ValueTask HandleAsync(IntakeCheckRequest message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        using Activity? stage = AgentTelemetry.StartStage(PlanningStage.CheckingScope, AgentNames.IntakeChecker, Id, traceParent);

        RunContext run = await RunContexts.ReadAsync(context, cancellationToken);
        await context.AddEventAsync(new PlanningProgressEvent(PlanningStage.CheckingScope, AgentNames.IntakeChecker, 0, StepCount), cancellationToken);

        AgentStepResult<IntakeVerdict> result;
        try
        {
            IReadOnlyList<string> sample = await sampleReader.ReadAsync(run.Project, cancellationToken);
            result = await step.JudgeAsync(client, sample, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Only the caller's own cancellation propagates; a timeout is a failed call.
            // The client chain already tried its fallbacks, so the host decides about a retry.
            await context.SendMessageAsync(
                new RunFailureRequest(
                    PlanningStage.CheckingScope,
                    FailureCode.ModelUnavailable,
                    $"The model call failed: {exception.GetType().Name}.",
                    Batch: null,
                    Digest: null,
                    IntakeCheck: message),
                targetId: null,
                cancellationToken);
            return;
        }

        IntakeDecision decision = await DecideAsync(result, context, cancellationToken);
        await context.AddEventAsync(new PlanningProgressEvent(PlanningStage.CheckingScope, AgentNames.IntakeChecker, StepCount, StepCount), cancellationToken);
        if (decision is IntakeDecision.Clarify clarify)
        {
            await context.YieldOutputAsync(new IntakeClarification(clarify.Summary, clarify.Questions), cancellationToken);
            return;
        }

        await context.AddEventAsync(new PlanningProgressEvent(PlanningStage.Analysing, AgentNames.RequirementsAnalyst, 0, run.TotalChunks), cancellationToken);
        await context.SendMessageAsync(new ChunkBatchRequest(ChunkPosition.Start, []), targetId: null, cancellationToken);
    }

    /// <summary>A usable verdict goes through the policy. An unusable one fails open, with one warning.</summary>
    private static async ValueTask<IntakeDecision> DecideAsync(AgentStepResult<IntakeVerdict> result, IWorkflowContext context, CancellationToken cancellationToken)
    {
        if (result.Output is { } verdict)
        {
            return IntakeVerdictPolicy.Decide(verdict);
        }

        await context.AddEventAsync(new PlanningWarningEvent(PlanningStage.CheckingScope, AgentNames.IntakeChecker, WarningCode.IntakeCheckInconclusive), cancellationToken);

        return new IntakeDecision.Proceed();
    }
}
