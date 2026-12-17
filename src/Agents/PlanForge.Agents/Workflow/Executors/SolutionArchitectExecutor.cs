using System.Diagnostics;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using PlanForge.Agents.Abstractions;
using PlanForge.Agents.Abstractions.ExternalTools;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Abstractions.Streaming;
using PlanForge.Agents.Agents;
using PlanForge.Agents.Agents.SolutionArchitect;
using PlanForge.Agents.Blueprint;

namespace PlanForge.Agents.Workflow.Executors;

/// <summary>
/// Asks the Solution Architect for a blueprint and has <see cref="BlueprintVerifier"/> check it. A rejected answer gets
/// one repair round that lists what was wrong. A verified blueprint is kept in the shared state for the decision step
/// and sent to the review port, which pauses the run. When no usable blueprint comes out, the failure step gets the digest
/// so a retry runs only this step.
/// </summary>
internal sealed class SolutionArchitectExecutor(
    ActivityContext traceParent,
    IChatClient client,
    SolutionArchitectStep step,
    PoolSkillIndexFactory pools) : Executor<RequirementsDigest>(PlanningTopology.ArchitectId)
{
    /// <summary>The first answer, and one repair round after it.</summary>
    private const int MaxRounds = 2;

    private const int StepCount = 1;

    protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder) =>
        base.ConfigureProtocol(protocolBuilder)
            .SendsMessage<BlueprintReviewRequest>()
            .SendsMessage<RunFailureRequest>();

    public override async ValueTask HandleAsync(RequirementsDigest message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        using Activity? stage = AgentTelemetry.StartStage(PlanningStage.DesigningBlueprint, AgentNames.SolutionArchitect, Id, traceParent);

        await context.AddEventAsync(new PlanningProgressEvent(PlanningStage.DesigningBlueprint, AgentNames.SolutionArchitect, 0, StepCount), cancellationToken);

        RunContext run = await RunContexts.ReadAsync(context, cancellationToken);
        PoolSkillIndex pool = await pools.CreateAsync(run.EffectiveScope, cancellationToken);
        BlueprintAttempt attempt = await TryDesignAsync(
            message,
            pool,
            new WorkflowEventTextSink(context, PlanningStage.DesigningBlueprint),
            new WorkflowEventCallSink(context, PlanningStage.DesigningBlueprint),
            cancellationToken);

        // One warning for the whole step, however many rounds it took, and also when the step failed.
        if (attempt.ExternalToolsUnavailable)
        {
            await context.AddEventAsync(new PlanningWarningEvent(PlanningStage.DesigningBlueprint, AgentNames.SolutionArchitect, WarningCode.ExternalToolsUnavailable), cancellationToken);
        }

        if (attempt.Blueprint is not { } blueprint)
        {
            await context.SendMessageAsync(
                new RunFailureRequest(PlanningStage.DesigningBlueprint, attempt.Code, attempt.Message, Batch: null, message), targetId: null, cancellationToken);
            return;
        }

        await context.QueueStateUpdateAsync(PlanningTopology.ProposedBlueprintKey, blueprint, PlanningTopology.SharedStateScope, cancellationToken);
        await context.AddEventAsync(new PlanningProgressEvent(PlanningStage.DesigningBlueprint, AgentNames.SolutionArchitect, StepCount, StepCount), cancellationToken);
        await context.SendMessageAsync(new BlueprintReviewRequest(blueprint), targetId: null, cancellationToken);
    }

    private async Task<BlueprintAttempt> TryDesignAsync(
        RequirementsDigest digest, PoolSkillIndex pool, IAgentTextSink textSink, IExternalToolCallSink callSink, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> errors = [];
        bool externalToolsUnavailable = false;
        ExternalToolUsage? usage = null;
        int callsSoFar = 0;

        for (int round = 0; round < MaxRounds; round++)
        {
            AgentStepResult<BlueprintProposal> result;
            try
            {
                result = await step.ProposeAsync(client, digest, pool, errors, textSink, callSink, callsSoFar + 1, cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                // Only the caller's own cancellation propagates; a timeout is a failed call.
                // The client chain already tried its fallbacks, so the host decides about a retry.
                return BlueprintAttempt.Unavailable($"The model call failed: {exception.GetType().Name}.") with { ExternalToolsUnavailable = externalToolsUnavailable };
            }

            callsSoFar += result.ExternalCalls.Count;
            externalToolsUnavailable |= result.ExternalToolsUnavailable;
            usage = Sum(usage, result.Usage);
            if (result.Output is not { } proposal)
            {
                errors = [result.Problem ?? "The answer was unusable."];
                continue;
            }

            BlueprintVerification verification = BlueprintVerifier.Verify(proposal, digest, pool, step.MaxReferencesPerChoice, result.ExternalCalls, usage);
            if (verification.Blueprint is { } blueprint)
            {
                return BlueprintAttempt.Success(blueprint) with { ExternalToolsUnavailable = externalToolsUnavailable };
            }

            errors = verification.Errors;
        }

        return BlueprintAttempt.Invalid("The Solution Architect gave no usable blueprint.") with { ExternalToolsUnavailable = externalToolsUnavailable };
    }

    /// <summary>Adds the usage of one round to that of the rounds before it.</summary>
    private static ExternalToolUsage? Sum(ExternalToolUsage? total, ExternalToolUsage? round) =>
        total is null ? round : round is null ? total : total.Add(round);

    private sealed record BlueprintAttempt(TechBlueprint? Blueprint, FailureCode Code, string Message)
    {
        /// <summary>Whether an external tool source was unavailable in any round of the step.</summary>
        public bool ExternalToolsUnavailable { get; init; }

        public static BlueprintAttempt Success(TechBlueprint blueprint) => new(blueprint, default, string.Empty);

        public static BlueprintAttempt Invalid(string message) => new(null, FailureCode.BlueprintInvalid, message);

        public static BlueprintAttempt Unavailable(string message) => new(null, FailureCode.ModelUnavailable, message);
    }
}
