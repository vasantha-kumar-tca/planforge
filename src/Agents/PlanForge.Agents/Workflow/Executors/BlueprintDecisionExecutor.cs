using System.Diagnostics;
using Microsoft.Agents.AI.Workflows;
using PlanForge.Agents.Abstractions;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Agents;
using PlanForge.Agents.Blueprint;

namespace PlanForge.Agents.Workflow.Executors;

/// <summary>
/// Receives the decision of the user from the review port, reports that it is applying it, and lets
/// <see cref="BlueprintDecisionApplier"/> make the swaps. The pool is read again, so counts and gaps are current at
/// approval. The approved blueprint is yielded as output and, with the digest, handed to the Task Decomposer; a decision that
/// does not fit ends the run with <see cref="FailureCode.BlueprintInvalid"/>.
/// </summary>
internal sealed class BlueprintDecisionExecutor(ActivityContext traceParent, PoolSkillIndexFactory pools)
    : Executor<BlueprintDecision>(PlanningTopology.DecisionId)
{
    private const int StepCount = 1;

    protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder) =>
        base.ConfigureProtocol(protocolBuilder).YieldsOutput<TechBlueprint>().YieldsOutput<RunFailed>().SendsMessage<TaskBreakdownRequest>();

    public override async ValueTask HandleAsync(BlueprintDecision message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        using Activity? stage = AgentTelemetry.StartStage(PlanningStage.ApplyingDecision, AgentNames.SolutionArchitect, Id, traceParent);

        await context.AddEventAsync(new PlanningProgressEvent(PlanningStage.ApplyingDecision, AgentNames.SolutionArchitect, 0, StepCount), cancellationToken);

        TechBlueprint proposed = await context.ReadStateAsync<TechBlueprint>(
                PlanningTopology.ProposedBlueprintKey, PlanningTopology.SharedStateScope, cancellationToken)
            ?? throw new InvalidOperationException("The proposed blueprint is missing from the workflow state.");

        RunContext run = await RunContexts.ReadAsync(context, cancellationToken);
        PoolSkillIndex pool = await pools.CreateAsync(run.EffectiveScope, cancellationToken);
        DecisionOutcome outcome = BlueprintDecisionApplier.Apply(proposed, message, pool);

        if (outcome.Blueprint is { } approved)
        {
            RequirementsDigest digest = await context.ReadStateAsync<RequirementsDigest>(
                    PlanningTopology.DigestKey, PlanningTopology.SharedStateScope, cancellationToken)
                ?? throw new InvalidOperationException("The requirements digest is missing from the workflow state.");

            await context.YieldOutputAsync(approved, cancellationToken);
            await context.SendMessageAsync(new TaskBreakdownRequest(approved, digest), targetId: null, cancellationToken);
            return;
        }

        string problem = outcome.Problem ?? "The decision does not fit the blueprint.";
        await context.YieldOutputAsync(new RunFailed(PlanningStage.ApplyingDecision, FailureCode.BlueprintInvalid, problem), cancellationToken);
    }
}
