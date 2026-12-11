using System.Diagnostics;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Tests.TestData;
using ReqMapper.Agents.Tests.TestDoubles;
using ReqMapper.Agents.Workflow;

namespace ReqMapper.Agents.Tests.Workflow;

/// <summary>The workflow's spans: one per executor, all inside the caller's trace (so the host's job span is their root).</summary>
public sealed class WorkflowTracingTests
{
    private const string StageSpan = "reqmapper.workflow.stage";
    private const int Parallelism = 2;

    private static readonly PlanningRunId _run = new(Guid.Parse("66666666-6666-6666-6666-666666666666"));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static async Task DriveAsync(InMemoryCheckpointStore store, Func<IPlanningWorkflow, IAsyncEnumerable<PlanningUpdate>> call)
    {
        InMemoryResourcePoolSource pool = new(PoolBuilder.DemoTeam.Snapshot, AllocationBuilder.Pool(AllocationBuilder.Person(1, 40, "Azure")));
        using ServiceProvider provider = AgentServices.Planning(new AnalystChatClient(), new InMemoryDocumentSource(3), store, pool: pool);
        using IServiceScope scope = provider.CreateScope();
        await foreach (PlanningUpdate _ in call(scope.ServiceProvider.GetRequiredService<IPlanningWorkflow>()).WithCancellation(Token))
        {
        }
    }

    private static Dictionary<string, string?> Tags(Activity activity) =>
        activity.TagObjects.ToDictionary(tag => tag.Key, tag => tag.Value?.ToString());

    [Fact]
    public async Task Every_executor_of_a_full_run_has_a_stage_span_inside_the_callers_trace()
    {
        using ActivityRecorder recorder = new();
        using Activity parent = recorder.StartParent();
        InMemoryCheckpointStore store = new();

        await DriveAsync(store, workflow => workflow.StartAsync(new StartPlanning(_run, InMemoryDocumentSource.Project, 12, Parallelism, TestAllocationPolicy.Default, PlanningPoolScope.EntirePool), Token));
        await DriveAsync(store, workflow => workflow.ResumeWithBlueprintDecisionAsync(new ResumePlanning(_run, Parallelism), new BlueprintDecision([]), Token));

        List<Dictionary<string, string?>> stages = [.. recorder.Spans.Where(span => span.OperationName == StageSpan).Select(Tags)];
        stages.Select(tags => tags["reqmapper.executor"]).Distinct().Order().ShouldBe(
            [.. new[] { PlanningTopology.StartId, PlanningTopology.IntakeCheckerId, PlanningTopology.BatcherId, PlanningTopology.WorkerId(0), PlanningTopology.WorkerId(1), PlanningTopology.CollectorId, PlanningTopology.ReducerId, PlanningTopology.ArchitectId, PlanningTopology.DecisionId, PlanningTopology.DecomposerId, PlanningTopology.AllocatorId }.Order()]);
        stages.Single(tags => tags["reqmapper.executor"] == PlanningTopology.ArchitectId)["reqmapper.stage"].ShouldBe(nameof(PlanningStage.DesigningBlueprint));
        stages.Single(tags => tags["reqmapper.executor"] == PlanningTopology.DecomposerId)["gen_ai.agent.name"].ShouldBe("TaskDecomposer");
        stages.Single(tags => tags["reqmapper.executor"] == PlanningTopology.AllocatorId)["reqmapper.stage"].ShouldBe(nameof(PlanningStage.AllocatingCapacity));
        stages.Single(tags => tags["reqmapper.executor"] == PlanningTopology.AllocatorId).ShouldNotContainKey("gen_ai.agent.name");
    }

    [Fact]
    public async Task Agent_steps_of_a_run_carry_the_agent_name_and_a_valid_outcome()
    {
        using ActivityRecorder recorder = new();
        using Activity parent = recorder.StartParent();

        await DriveAsync(new InMemoryCheckpointStore(), workflow => workflow.StartAsync(new StartPlanning(_run, InMemoryDocumentSource.Project, 12, Parallelism, TestAllocationPolicy.Default, PlanningPoolScope.EntirePool), Token));

        List<Dictionary<string, string?>> steps = [.. recorder.Spans.Where(span => span.OperationName is "RequirementsAnalyst" or "SolutionArchitect").Select(Tags)];
        steps.ShouldNotBeEmpty();
        steps.ShouldAllBe(tags => tags["reqmapper.step.outcome"] == "Valid" && tags["gen_ai.agent.name"] != null);
    }

    [Fact]
    public async Task A_run_without_a_listener_works_as_before()
    {
        InMemoryCheckpointStore store = new();

        await Should.NotThrowAsync(() => DriveAsync(store, workflow => workflow.StartAsync(new StartPlanning(_run, InMemoryDocumentSource.Project, 12, Parallelism, TestAllocationPolicy.Default, PlanningPoolScope.EntirePool), Token)));
    }
}
