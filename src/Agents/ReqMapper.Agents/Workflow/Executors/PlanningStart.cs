using System.Diagnostics;
using Microsoft.Agents.AI.Workflows;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Agents;

namespace ReqMapper.Agents.Workflow.Executors;

/// <summary>
/// The first step: counts the run's chunks, keeps the run's context for the other steps and asks for the first batch.
/// </summary>
internal sealed class PlanningStart(ActivityContext traceParent, IRequirementsDocumentSource source) : Executor<StartPlanning>(PlanningTopology.StartId)
{
    protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder) =>
        base.ConfigureProtocol(protocolBuilder).SendsMessage<ChunkBatchRequest>();

    public override async ValueTask HandleAsync(StartPlanning message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        using Activity? stage = AgentTelemetry.StartStage(PlanningStage.Analysing, AgentNames.RequirementsAnalyst, Id, traceParent);

        int total = await source.CountChunksAsync(message.Project, cancellationToken);

        await context.QueueStateUpdateAsync(
            PlanningTopology.RunContextKey, new RunContext(message.Project, total, message.ProjectWeeks, message.Policy), PlanningTopology.SharedStateScope, cancellationToken);
        await context.AddEventAsync(new PlanningProgressEvent(PlanningStage.Analysing, AgentNames.RequirementsAnalyst, 0, total), cancellationToken);
        await context.SendMessageAsync(new ChunkBatchRequest(ChunkPosition.Start, []), targetId: null, cancellationToken);
    }
}
