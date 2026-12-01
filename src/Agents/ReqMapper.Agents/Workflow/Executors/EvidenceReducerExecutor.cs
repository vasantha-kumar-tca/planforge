using Microsoft.Agents.AI.Workflows;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Analysis;

namespace ReqMapper.Agents.Workflow.Executors;

/// <summary>
/// The last step of the analysis: C# merges all verified findings into the digest, yields it as output and hands it on to
/// the Solution Architect.
/// </summary>
internal sealed class EvidenceReducerExecutor(EvidenceReducer reducer) : Executor<AnalysisComplete>(PlanningTopology.ReducerId)
{
    protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder) =>
        base.ConfigureProtocol(protocolBuilder).YieldsOutput<RequirementsDigest>().SendsMessage<RequirementsDigest>();

    public override async ValueTask HandleAsync(AnalysisComplete message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        RequirementsDigest digest = reducer.Reduce(message.Findings);
        await context.YieldOutputAsync(digest, cancellationToken);
        await context.SendMessageAsync(digest, targetId: null, cancellationToken);
    }
}
