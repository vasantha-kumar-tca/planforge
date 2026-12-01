using Microsoft.Agents.AI.Workflows;
using MafWorkflow = Microsoft.Agents.AI.Workflows.Workflow;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Agents.RequirementsAnalyst;
using ReqMapper.Agents.Analysis;
using ReqMapper.Agents.Workflow.Executors;

namespace ReqMapper.Agents.Workflow;

/// <summary>
/// Builds the planning graph, fresh for every run (executors hold state). The graph's shape depends on K, the
/// number of parallel analyst workers, which is stored with the run; a checkpoint resumes only on the same shape.
/// </summary>
/// <remarks>
/// Start, then batcher, which fans out to K workers; a fan-in barrier collects them into the collector; the
/// collector loops back to the batcher for the next batch or the retry pass, or ends in the reducer or the
/// failure step. Bump <see cref="PlanningTopology.Version"/> when this method changes the shape.
/// </remarks>
internal sealed class PlanningWorkflowFactory(
    IRequirementsDocumentSource source,
    RequirementsAnalystStep step,
    ChunkAnalysisVerifier verifier,
    EvidenceReducer reducer,
    IOptions<ReqMapperAgentsOptions> options)
{
    public MafWorkflow Create(int parallelism, IChatClient analystClient)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(parallelism, ReqMapperAgentsOptions.MinMapParallelism);
        ArgumentNullException.ThrowIfNull(analystClient);

        PlanningStart start = new(source);
        ChunkBatcher batcher = new(source, parallelism, options);
        List<ExecutorBinding> workers = [.. Enumerable.Range(0, parallelism).Select(slot => (ExecutorBinding)new AnalystWorker(slot, analystClient, step, verifier))];
        EvidenceCollector collector = new(parallelism);
        EvidenceReducerExecutor reduceStep = new(reducer);
        RunFailure failure = new();

        return new WorkflowBuilder(start)
            .AddEdge(start, batcher)
            .AddFanOutEdge<ChunkSlice>(batcher, workers, (slice, _) => slice is { } own ? [own.Slot] : [])
            .AddFanInBarrierEdge(workers, collector)
            .AddEdge(collector, batcher)
            .AddEdge(collector, reduceStep)
            .AddEdge(collector, failure)
            .WithOutputFrom(reduceStep, failure)
            .Build();
    }
}
