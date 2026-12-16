using System.Diagnostics;
using Microsoft.Agents.AI.Workflows;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Agents;
using PlanForge.Agents.Analysis;

namespace PlanForge.Agents.Workflow.Executors;

/// <summary>
/// The last step of the analysis: C# merges all verified findings into the digest, yields it as output and hands it on to
/// the Solution Architect. The digest is also kept in the shared state, for the Task Decomposer after the approval.
/// </summary>
internal sealed class EvidenceReducerExecutor(ActivityContext traceParent, EvidenceReducer reducer) : Executor<AnalysisComplete>(PlanningTopology.ReducerId)
{
    protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder) =>
        base.ConfigureProtocol(protocolBuilder).YieldsOutput<RequirementsDigest>().SendsMessage<RequirementsDigest>();

    public override async ValueTask HandleAsync(AnalysisComplete message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        using Activity? stage = AgentTelemetry.StartStage(PlanningStage.Analysing, agentName: null, Id, traceParent);

        RequirementsDigest digest = reducer.Reduce(message.Findings);
        await context.QueueStateUpdateAsync(PlanningTopology.DigestKey, digest, PlanningTopology.SharedStateScope, cancellationToken);
        await context.YieldOutputAsync(digest, cancellationToken);
        await context.SendMessageAsync(digest, targetId: null, cancellationToken);
    }
}
