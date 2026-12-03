using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;

namespace ReqMapper.Application.Tests.TestData;

/// <summary>
/// Builds a stored plan version 1 with a pool of one member. Epic E1 holds story S1.1 (T1, 20 h, given to the member,
/// who owns the story; T2, 10 h, a skill gap). Epic E2 holds story S2.1 (T3, 5 h, no capacity left). The member has
/// 256 available hours, of which 20 are assigned.
/// </summary>
internal static class PlanVersionBuilder
{
    public const decimal AvailableHours = 256m;
    public const decimal MaxTaskHours = 400m;

    public static readonly Guid MemberId = Guid.Parse("c1b2a3d4-0000-4000-8000-000000000001");

    public static readonly Guid OtherMemberId = Guid.Parse("c1b2a3d4-0000-4000-8000-000000000002");

    public static StoredPlanVersion First(ProjectId? projectId = null, decimal available = AvailableHours, Guid? memberId = null)
    {
        var member = new ReqMapper.Agents.Abstractions.Matching.MemberId(memberId ?? MemberId);
        PlanVersion version = PlanVersion.CreateFirst(
            ProjectBuilder.Owner, projectId ?? ProjectId.New(), ReqMapper.Domain.Planning.PlanningRunId.New(), 1, ProjectBuilder.Now);
        var content = new PlanContent(
            PlanningUpdates.Blueprint,
            [new PlanEpic("E1", "Invoicing", "Create invoices."), new PlanEpic("E2", "Reporting", null)],
            [new PlanStory("S1.1", "E1", "Invoice entry", null), new PlanStory("S2.1", "E2", "Monthly report", null)],
            [Task("T1", 20m), Task("T2", 10m, "Frontend"), Task("T3", 5m, "Backend", "S2.1")],
            new AllocationResult(
                [new Assignment("T1", member, 20m)],
                [new UnassignedTask("T2", UnassignedReason.NoQualifiedMember), new UnassignedTask("T3", UnassignedReason.InsufficientCapacity)],
                [new MemberLoad(member, available, 20m)],
                [new StoryOwner("S1.1", member, 20m)]),
            new PoolAvailability([new MemberAvailability(member, [], 40m, 0m)], []),
            new AllocationPolicy(0.8m, 4m, MaxTaskHours),
            8);
        return new StoredPlanVersion(version, content);
    }

    /// <summary>The same plan with a second member in its pool, who has nothing assigned.</summary>
    public static StoredPlanVersion WithOtherMember(StoredPlanVersion stored)
    {
        var other = new ReqMapper.Agents.Abstractions.Matching.MemberId(OtherMemberId);
        PlanContent content = stored.Content;
        return stored with
        {
            Content = content with
            {
                Pool = content.Pool with { Members = [.. content.Pool.Members, new MemberAvailability(other, [], 40m, 0m)] },
                Allocation = content.Allocation with { Loads = [.. content.Allocation.Loads, new MemberLoad(other, AvailableHours, 0m)] },
            },
        };
    }

    /// <summary>The same plan with these tasks pinned to these members.</summary>
    public static StoredPlanVersion WithPins(StoredPlanVersion stored, params (string TaskId, Guid MemberId)[] pins) =>
        stored with
        {
            Content = stored.Content with
            {
                Pins = [.. pins.Select(pin => new TaskPin(pin.TaskId, new ReqMapper.Agents.Abstractions.Matching.MemberId(pin.MemberId)))],
            },
        };

    public static PlanTask Task(string taskId, decimal hours, string layer = "Backend", string storyId = "S1.1") =>
        new(taskId, storyId, $"Task {taskId}", layer, "C#", "C#", 3, hours, []);
}
