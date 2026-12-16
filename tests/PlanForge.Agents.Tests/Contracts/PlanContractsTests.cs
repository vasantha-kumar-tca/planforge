using System.Text.Json;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Tests.Contracts;

public sealed class PlanContractsTests
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Plan_proposal_survives_a_json_round_trip()
    {
        var member = new MemberId(Guid.Parse("11111111-1111-1111-1111-111111111111"));
        var proposal = new PlanProposal(
            new TechBlueprint([]),
            [new PlanEpic("E1", "Billing", "Invoices and payments.")],
            [new PlanStory("S1.1", "E1", "Invoice API", null)],
            [new PlanTask("T1", "S1.1", "Build API", "Backend", "C#", "csharp", 3, 40m, [])],
            new AllocationResult(
                [new Assignment("T1", member, 40m)],
                [new UnassignedTask("T2", UnassignedReason.InsufficientCapacity)],
                [new MemberLoad(member, 100m, 40m)],
                [new StoryOwner("S1.1", member, 40m)]),
            new PoolAvailability(
                [new MemberAvailability(member, [new SkillLevel("csharp", 4)], 40m, 0m)],
                [new ConfirmedAliasGroup("csharp", ["csharp", "c#"])]),
            new AllocationPolicy(0.85m, 8m, 80m),
            12);

        PlanProposal? restored = JsonSerializer.Deserialize<PlanProposal>(JsonSerializer.Serialize(proposal, _json), _json);

        Assert.NotNull(restored);
        Assert.Equal(member, restored.Allocation.Assignments[0].MemberId);
        Assert.Equal(40m, restored.Tasks[0].EstimatedHours);
        Assert.Equal("S1.1", restored.Tasks[0].StoryId);
        Assert.Equal(new PlanEpic("E1", "Billing", "Invoices and payments."), restored.Epics[0]);
        Assert.Equal(new PlanStory("S1.1", "E1", "Invoice API", null), restored.Stories[0]);
        Assert.Equal(new StoryOwner("S1.1", member, 40m), restored.Allocation.StoryOwners[0]);
        Assert.Equal(UnassignedReason.InsufficientCapacity, restored.Allocation.Unassigned[0].Reason);
        Assert.Equal(0.85m, restored.Policy.CapacityCeiling);
        Assert.Equal(["csharp", "c#"], restored.Pool.AliasGroups[0].SkillKeys);
    }

    [Fact]
    public void Planning_stages_and_failure_code_for_the_task_steps_exist()
    {
        Assert.True(Enum.IsDefined(PlanningStage.DecomposingTasks));
        Assert.True(Enum.IsDefined(PlanningStage.AllocatingCapacity));
        Assert.True(Enum.IsDefined(FailureCode.TasksInvalid));
    }
}
