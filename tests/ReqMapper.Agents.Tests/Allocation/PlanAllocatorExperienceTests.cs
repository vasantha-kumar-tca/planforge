using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Allocation;
using static ReqMapper.Agents.Tests.TestData.AllocationBuilder;
using static ReqMapper.Agents.Tests.TestData.PoolBuilder;

namespace ReqMapper.Agents.Tests.Allocation;

/// <summary>Years of experience only break ties between otherwise equal candidates (ADR 0058).</summary>
public sealed class PlanAllocatorExperienceTests
{
    private readonly PlanAllocator _allocator = new();

    private AllocationResult Allocate(PoolAvailability pool, params PlanTask[] tasks) => _allocator.Allocate(Request(pool, tasks));

    private static MemberAvailability Member(int number, decimal hours, int? totalYears, int proficiency = 3, int? skillYears = null) =>
        new(Id(number), [new SkillLevel(Key("C#"), proficiency, skillYears)], hours, 0m, totalYears);

    private static PlanTask CSharpTask() => Task("T1", "C#", 10m, minimumProficiency: 3);

    private static void ShouldGoTo(AllocationResult result, int number) =>
        result.Assignments.ShouldBe([new Assignment("T1", Id(number), 10m)]);

    [Fact]
    public void With_everything_else_equal_the_member_with_fewer_skill_years_gets_the_task()
    {
        ShouldGoTo(Allocate(Pool(Member(1, 40m, 10, skillYears: 6), Member(2, 40m, 10, skillYears: 2)), CSharpTask()), 2);
    }

    [Fact]
    public void With_equal_skill_years_the_member_with_fewer_total_years_gets_the_task()
    {
        ShouldGoTo(Allocate(Pool(Member(1, 40m, 10, skillYears: 2), Member(2, 40m, 3, skillYears: 2)), CSharpTask()), 2);
    }

    [Fact]
    public void Recorded_skill_years_come_before_unrecorded_ones()
    {
        ShouldGoTo(Allocate(Pool(Member(1, 40m, null), Member(2, 40m, null, skillYears: 9)), CSharpTask()), 2);
    }

    [Fact]
    public void Recorded_total_years_come_before_unrecorded_ones()
    {
        ShouldGoTo(Allocate(Pool(Member(1, 40m, null), Member(2, 40m, 20)), CSharpTask()), 2);
    }

    [Fact]
    public void A_smaller_proficiency_gap_beats_fewer_years()
    {
        ShouldGoTo(Allocate(Pool(Member(1, 40m, 1, proficiency: 5, skillYears: 1), Member(2, 40m, 30, proficiency: 3, skillYears: 20)), CSharpTask()), 2);
    }

    [Fact]
    public void A_member_who_qualifies_for_fewer_tasks_beats_a_member_with_fewer_years()
    {
        MemberAvailability specialist = new(Id(1), [new SkillLevel(Key("C#"), 3, 20)], 40m, 0m, 30);
        MemberAvailability generalist = new(Id(2), [new SkillLevel(Key("C#"), 3, 1), new SkillLevel(Key("SQL"), 3, 1)], 40m, 0m, 2);

        AllocationResult result = Allocate(Pool(generalist, specialist), CSharpTask(), Task("T2", "SQL", 10m, minimumProficiency: 3));

        result.Assignments.ShouldContain(new Assignment("T1", Id(1), 10m));
    }

    [Fact]
    public void Years_beat_free_hours()
    {
        ShouldGoTo(Allocate(Pool(Member(1, 80m, 10, skillYears: 6), Member(2, 20m, 10, skillYears: 2)), CSharpTask()), 2);
    }

    [Fact]
    public void The_result_does_not_depend_on_the_order_of_the_members()
    {
        MemberAvailability[] members = [Member(1, 40m, 10, skillYears: 6), Member(2, 40m, 3, skillYears: 2), Member(3, 40m, null)];

        AllocationResult forward = Allocate(Pool(members), CSharpTask());
        AllocationResult reversed = Allocate(Pool([.. members.Reverse()]), CSharpTask());

        reversed.Assignments.ShouldBe(forward.Assignments);
        ShouldGoTo(forward, 2);
    }
}
