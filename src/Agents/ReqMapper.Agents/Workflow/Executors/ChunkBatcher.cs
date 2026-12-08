using System.Diagnostics;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.Options;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Agents;

namespace ReqMapper.Agents.Workflow.Executors;

/// <summary>
/// Reads the next batch of chunks (K workers times the batch size, or a retry list) and deals it out to the
/// workers, one slice each. Every worker gets a slice, empty or not, so the barrier always completes.
/// </summary>
internal sealed class ChunkBatcher(ActivityContext traceParent, IRequirementsDocumentSource source, int parallelism, IOptions<ReqMapperAgentsOptions> options)
    : Executor<ChunkBatchRequest>(PlanningTopology.BatcherId)
{
    protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder) =>
        base.ConfigureProtocol(protocolBuilder).SendsMessage<ChunkSlice>();

    public override async ValueTask HandleAsync(ChunkBatchRequest message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        using Activity? stage = AgentTelemetry.StartStage(PlanningStage.Analysing, AgentNames.RequirementsAnalyst, Id, traceParent);

        IReadOnlyList<RequirementsChunk> chunks = message.RetryChunks.Count > 0
            ? message.RetryChunks
            : await ReadBatchAsync(message.After, context, cancellationToken);

        for (int slot = 0; slot < parallelism; slot++)
        {
            int ownSlot = slot;
            IReadOnlyList<RequirementsChunk> own = [.. chunks.Where((_, index) => index % parallelism == ownSlot)];
            await context.SendMessageAsync(new ChunkSlice(slot, own), targetId: null, cancellationToken);
        }
    }

    private async Task<IReadOnlyList<RequirementsChunk>> ReadBatchAsync(ChunkPosition after, IWorkflowContext context, CancellationToken cancellationToken)
    {
        RunContext run = await RunContexts.ReadAsync(context, cancellationToken);
        int batchSize = parallelism * options.Value.MapBatchSizePerWorker;

        List<RequirementsChunk> chunks = [];
        await foreach (RequirementsChunk chunk in source.ReadChunksAsync(run.Project, after, batchSize, cancellationToken))
        {
            chunks.Add(chunk);
        }

        return chunks;
    }
}
