using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Application.Tests.TestData;

namespace ReqMapper.Application.Tests.Helpers.Plans;

public sealed class PlanTaskMatcherTests
{
    private static readonly Guid _asha = Guid.Parse("00000000-0000-4000-8000-00000000000a");
    private static readonly PlanEpic _epic = new("E1", "Invoicing", null);
    private static readonly PlanStory _story = new("S1.1", "E1", "Invoice entry", null);
    private static readonly ClassifiedTask _task = new(
        PlanVersionBuilder.Task("T1", 20m), PlanTaskStatus.Assigned, [new Assignment("T1", new MemberId(_asha), 20m)], null);

    [Fact]
    public void No_filter_matches_every_task()
    {
        Matches(PlanBreakdownFilter.None).ShouldBeTrue();
    }

    [Theory]
    [InlineData("t1")]
    [InlineData("TASK T1")]
    [InlineData("s1.1")]
    [InlineData("entry")]
    [InlineData("e1")]
    [InlineData("INVOICING")]
    public void Text_matches_the_id_or_title_of_the_task_story_or_epic_ignoring_case(string text)
    {
        Matches(new PlanBreakdownFilter(text, null, null, null)).ShouldBeTrue();
    }

    [Fact]
    public void Text_that_is_nowhere_does_not_match()
    {
        Matches(new PlanBreakdownFilter("report", null, null, null)).ShouldBeFalse();
    }

    [Fact]
    public void The_assignee_matches_the_assignees_of_the_task()
    {
        Matches(new PlanBreakdownFilter(null, _asha, null, null)).ShouldBeTrue();
        Matches(new PlanBreakdownFilter(null, Guid.NewGuid(), null, null)).ShouldBeFalse();
    }

    [Fact]
    public void The_layer_matches_ignoring_case_and_the_status_exactly()
    {
        Matches(new PlanBreakdownFilter(null, null, "backend", null)).ShouldBeTrue();
        Matches(new PlanBreakdownFilter(null, null, "Frontend", null)).ShouldBeFalse();
        Matches(new PlanBreakdownFilter(null, null, null, PlanTaskStatus.Assigned)).ShouldBeTrue();
        Matches(new PlanBreakdownFilter(null, null, null, PlanTaskStatus.SkillGap)).ShouldBeFalse();
    }

    [Fact]
    public void Every_filter_that_is_set_must_hold()
    {
        Matches(new PlanBreakdownFilter("invoicing", _asha, "Backend", PlanTaskStatus.Assigned)).ShouldBeTrue();
        Matches(new PlanBreakdownFilter("invoicing", _asha, "Backend", PlanTaskStatus.Unassigned)).ShouldBeFalse();
    }

    private static bool Matches(PlanBreakdownFilter filter) => PlanTaskMatcher.Matches(_task, _story, _epic, filter);
}
