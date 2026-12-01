using Microsoft.Agents.AI.Workflows;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Blueprint;

namespace ReqMapper.Agents.Workflow.Executors;

/// <summary>
/// Receives the decision of the user from the review port, reports that it is applying it, and lets
/// <see cref="BlueprintDecisionApplier"/> make the swaps. The pool is read again, so counts and gaps are current at
/// approval. The result is the run's output: the approved blueprint, or <see cref="FailureCode.BlueprintInvalid"/>.
/// </summary>
internal sealed class BlueprintDecisionExecutor(PoolSkillIndexFactory pools)
    : Executor<BlueprintDecision>(PlanningTopology.DecisionId)
{
    private const int StepCount = 1;

    protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder) =>
        base.ConfigureProtocol(protocolBuilder).YieldsOutput<TechBlueprint>().YieldsOutput<RunFailed>();

    public override async ValueTask HandleAsync(BlueprintDecision message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        await context.AddEventAsync(new PlanningProgressEvent(PlanningStage.ApplyingDecision, AgentNames.SolutionArchitect, 0, StepCount), cancellationToken);

        TechBlueprint proposed = await context.ReadStateAsync<TechBlueprint>(
                PlanningTopology.ProposedBlueprintKey, PlanningTopology.SharedStateScope, cancellationToken)
            ?? throw new InvalidOperationException("The proposed blueprint is missing from the workflow state.");

        PoolSkillIndex pool = await pools.CreateAsync(cancellationToken);
        DecisionOutcome outcome = BlueprintDecisionApplier.Apply(proposed, message, pool);

        if (outcome.Blueprint is { } approved)
        {
            await context.YieldOutputAsync(approved, cancellationToken);
            return;
        }

        string problem = outcome.Problem ?? "The decision does not fit the blueprint.";
        await context.YieldOutputAsync(new RunFailed(PlanningStage.ApplyingDecision, FailureCode.BlueprintInvalid, problem), cancellationToken);
    }
}
