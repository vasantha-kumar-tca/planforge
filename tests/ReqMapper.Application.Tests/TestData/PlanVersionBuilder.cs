using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;

namespace ReqMapper.Application.Tests.TestData;

/// <summary>
/// Builds a stored plan version 1 with a pool of one member: task T1 (20 h) is given to the member, task T2 (10 h)
/// is unassigned. The member has 256 available hours, of which 20 are assigned.
/// </summary>
internal static class PlanVersionBuilder
{
    public const decimal AvailableHours = 256m;
    public const decimal MaxTaskHours = 400m;

    public static readonly Guid MemberId = Guid.Parse("c1b2a3d4-0000-4000-8000-000000000001");

    public static StoredPlanVersion First(ProjectId? projectId = null, decimal available = AvailableHours, Guid? memberId = null)
    {
        var member = new ReqMapper.Agents.Abstractions.Matching.MemberId(memberId ?? MemberId);
        PlanVersion version = PlanVersion.CreateFirst(
            ProjectBuilder.Owner, projectId ?? ProjectId.New(), ReqMapper.Domain.Planning.PlanningRunId.New(), 1, ProjectBuilder.Now);
        var content = new PlanContent(
            PlanningUpdates.Blueprint,
            [Task("T1", 20m), Task("T2", 10m)],
            new AllocationResult(
                [new Assignment("T1", member, 20m)],
                [new UnassignedTask("T2", UnassignedReason.NoQualifiedMember)],
                [new MemberLoad(member, available, 20m)]),
            new PoolAvailability([new MemberAvailability(member, [], 40m, 0m)], []),
            new AllocationPolicy(0.8m, 4m, MaxTaskHours),
            8);
        return new StoredPlanVersion(version, content);
    }

    public static PlanTask Task(string taskId, decimal hours) =>
        new(taskId, $"Task {taskId}", "Backend", "C#", "C#", 3, hours, []);
}
