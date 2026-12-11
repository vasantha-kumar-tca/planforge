using System.Diagnostics;
using Microsoft.Agents.AI.Workflows;
using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Agents;

namespace ReqMapper.Agents.Workflow.Executors;

/// <summary>
/// The last step: reads the pool's availability and lets <see cref="IPlanAllocator"/> assign the verified tasks within
/// capacity. No model is involved. The plan, with the pool and policy it used, is the run's final output.
/// </summary>
internal sealed class CapacityAllocatorExecutor(ActivityContext traceParent, IPlanAllocator allocator, IResourcePoolSource pool)
    : Executor<TaskBreakdown>(PlanningTopology.AllocatorId)
{
    private const int StepCount = 1;

    protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder) =>
        base.ConfigureProtocol(protocolBuilder).YieldsOutput<PlanProposal>();

    public override async ValueTask HandleAsync(TaskBreakdown message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        using Activity? stage = AgentTelemetry.StartStage(PlanningStage.AllocatingCapacity, agentName: null, Id, traceParent);

        await context.AddEventAsync(new PlanningProgressEvent(PlanningStage.AllocatingCapacity, agentName: null, 0, StepCount), cancellationToken);

        RunContext run = await RunContexts.ReadAsync(context, cancellationToken);
        PoolAvailability availability = await pool.GetAvailabilityAsync(run.EffectiveScope.MemberIds, cancellationToken);
        AllocationResult allocation = allocator.Allocate(new AllocationRequest(message.Tasks, availability, run.Policy, run.ProjectWeeks, []));

        await context.AddEventAsync(new PlanningProgressEvent(PlanningStage.AllocatingCapacity, agentName: null, StepCount, StepCount), cancellationToken);
        await context.YieldOutputAsync(
            new PlanProposal(message.Blueprint, message.Epics, message.Stories, message.Tasks, allocation, availability, run.Policy, run.ProjectWeeks), cancellationToken);
    }
}
