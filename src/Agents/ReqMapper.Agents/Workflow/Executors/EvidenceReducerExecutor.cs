using Microsoft.Agents.AI.Workflows;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Analysis;

namespace ReqMapper.Agents.Workflow.Executors;

/// <summary>The last step of the analysis: C# merges all verified findings into the digest and yields it.</summary>
internal sealed class EvidenceReducerExecutor(EvidenceReducer reducer) : Executor<AnalysisComplete>(PlanningTopology.ReducerId)
{
    protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder) =>
        base.ConfigureProtocol(protocolBuilder).YieldsOutput<RequirementsDigest>();

    public override async ValueTask HandleAsync(AnalysisComplete message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        RequirementsDigest digest = reducer.Reduce(message.Findings);
        await context.YieldOutputAsync(digest, cancellationToken);
    }
}
