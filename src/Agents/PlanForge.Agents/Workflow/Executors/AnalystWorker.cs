using System.Diagnostics;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using PlanForge.Agents.Abstractions;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Agents;
using PlanForge.Agents.Agents.RequirementsAnalyst;
using PlanForge.Agents.Analysis;

namespace PlanForge.Agents.Workflow.Executors;

/// <summary>
/// One of K parallel workers. It analyses its chunks one after the other, so at most K model calls run at once.
/// Each answer goes through <see cref="ChunkAnalysisVerifier"/>; a chunk whose call failed or whose answer was
/// unusable after repair becomes a <see cref="ChunkFailure"/> instead of failing the worker.
/// </summary>
internal sealed class AnalystWorker(
    ActivityContext traceParent,
    int slot,
    IChatClient client,
    RequirementsAnalystStep step,
    ChunkAnalysisVerifier verifier) : Executor<ChunkSlice>(PlanningTopology.WorkerId(slot))
{
    protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder) =>
        base.ConfigureProtocol(protocolBuilder).SendsMessage<ChunkEvidence>();

    public override async ValueTask HandleAsync(ChunkSlice message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        using Activity? stage = AgentTelemetry.StartStage(PlanningStage.Analysing, AgentNames.RequirementsAnalyst, Id, traceParent);

        List<ChunkFindings> findings = [];
        List<ChunkFailure> failures = [];

        foreach (RequirementsChunk chunk in message.Chunks)
        {
            AgentStepResult<ChunkAnalysis> result;
            try
            {
                result = await step.AnalyseAsync(client, chunk, cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                // Only the caller's own cancellation propagates; a timeout is a failed call.
                // The client chain already tried its fallbacks; the chunk gets one more try in the retry pass.
                failures.Add(new ChunkFailure(chunk, $"The model call failed: {exception.GetType().Name}."));
                continue;
            }

            if (result.Output is { } analysis)
            {
                findings.Add(verifier.Verify(analysis, chunk));
            }
            else
            {
                failures.Add(new ChunkFailure(chunk, result.Problem ?? "The answer was unusable."));
            }
        }

        await context.SendMessageAsync(new ChunkEvidence(message.Slot, findings, failures), targetId: null, cancellationToken);
    }
}
