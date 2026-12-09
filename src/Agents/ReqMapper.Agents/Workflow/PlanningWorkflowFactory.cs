using System.Diagnostics;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Agents.IntakeChecker;
using ReqMapper.Agents.Agents.RequirementsAnalyst;
using ReqMapper.Agents.Agents.SolutionArchitect;
using ReqMapper.Agents.Agents.TaskDecomposer;
using ReqMapper.Agents.Analysis;
using ReqMapper.Agents.Blueprint;
using ReqMapper.Agents.Workflow.Executors;
using MafWorkflow = Microsoft.Agents.AI.Workflows.Workflow;

namespace ReqMapper.Agents.Workflow;

/// <summary>
/// Builds the planning graph, fresh for every run (executors hold state). The graph's shape depends on K, the
/// number of parallel analyst workers, which is stored with the run; a checkpoint resumes only on the same shape.
/// </summary>
/// <remarks>
/// Start, then the Intake Checker, which ends the run when the documents describe nothing to build and otherwise hands on to the batcher, which fans out to K workers; a fan-in barrier collects them into the collector; the
/// collector loops back to the batcher for the next batch or the retry pass, or goes on to the reducer or the
/// failure step. The reducer feeds the Solution Architect, which sends its verified blueprint to the review port (a
/// pause for the user) and then to the decision step, which sends the approved blueprint to the Task Decomposer. Its verified
/// tasks go to the capacity allocator, whose plan is the final output. The failure step offers a retry through the retry port and,
/// when accepted, sends the failed work to the Intake Checker, the batcher, the Solution Architect or the Task Decomposer. Bump <see cref="PlanningTopology.Version"/> when this method changes the shape.
/// </remarks>
internal sealed class PlanningWorkflowFactory(
    IRequirementsDocumentSource source,
    IntakeCheckerStep intakeStep,
    IntakeSampleReader intakeSample,
    RequirementsAnalystStep step,
    ChunkAnalysisVerifier verifier,
    EvidenceReducer reducer,
    SolutionArchitectStep architectStep,
    TaskDecomposerStep decomposerStep,
    IPlanAllocator allocator,
    IResourcePoolSource pool,
    PoolSkillIndexFactory pools,
    IOptions<ReqMapperAgentsOptions> options)
{
    public MafWorkflow Create(int parallelism, IChatClient intakeClient, IChatClient analystClient, IChatClient architectClient, IChatClient decomposerClient, ActivityContext traceParent)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(parallelism, ReqMapperAgentsOptions.MinMapParallelism);
        ArgumentNullException.ThrowIfNull(intakeClient);
        ArgumentNullException.ThrowIfNull(analystClient);
        ArgumentNullException.ThrowIfNull(architectClient);
        ArgumentNullException.ThrowIfNull(decomposerClient);

        PlanningStart start = new(traceParent, source);
        IntakeCheckExecutor intake = new(traceParent, intakeClient, intakeSample, intakeStep);
        ChunkBatcher batcher = new(traceParent, source, parallelism, options);
        List<ExecutorBinding> workers = [.. Enumerable.Range(0, parallelism).Select(slot => (ExecutorBinding)new AnalystWorker(traceParent, slot, analystClient, step, verifier))];
        EvidenceCollector collector = new(traceParent, parallelism);
        EvidenceReducerExecutor reduceStep = new(traceParent, reducer);
        SolutionArchitectExecutor architect = new(traceParent, architectClient, architectStep, pools);
        ExecutorBinding reviewPort = RequestPort.Create<BlueprintReviewRequest, BlueprintDecision>(PlanningTopology.ReviewPortId);
        BlueprintDecisionExecutor decision = new(traceParent, pools);
        TaskDecomposerExecutor decomposer = new(traceParent, decomposerClient, decomposerStep, pools);
        CapacityAllocatorExecutor allocatorStep = new(traceParent, allocator, pool);
        RunFailure failure = new(traceParent);
        ExecutorBinding retryPort = RequestPort.Create<RetryOffer, RetryAccepted>(PlanningTopology.RetryPortId);

        return new WorkflowBuilder(start)
            .AddEdge(start, intake)
            .AddEdge(intake, batcher)
            .AddEdge(intake, failure)
            .AddFanOutEdge<ChunkSlice>(batcher, workers, (slice, _) => slice is { } own ? [own.Slot] : [])
            .AddFanInBarrierEdge(workers, collector)
            .AddEdge(collector, batcher)
            .AddEdge(collector, reduceStep)
            .AddEdge(collector, failure)
            .AddEdge(reduceStep, architect)
            .AddEdge(architect, reviewPort)
            .AddEdge(reviewPort, decision)
            .AddEdge(architect, failure)
            .AddEdge(failure, retryPort)
            .AddEdge(retryPort, failure)
            .AddEdge(failure, intake)
            .AddEdge(failure, batcher)
            .AddEdge(failure, architect)
            .AddEdge(decision, decomposer)
            .AddEdge(decomposer, allocatorStep)
            .AddEdge(decomposer, failure)
            .AddEdge(failure, decomposer)
            .WithOutputFrom(intake, reduceStep, decision, allocatorStep)
            .Build();
    }
}
