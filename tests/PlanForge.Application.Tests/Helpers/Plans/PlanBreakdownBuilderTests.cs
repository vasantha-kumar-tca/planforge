using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Helpers.Plans;
using PlanForge.Application.Models.Plans;
using PlanForge.Application.Tests.TestData;

namespace PlanForge.Application.Tests.Helpers.Plans;

public sealed class PlanBreakdownBuilderTests
{
    private static readonly Dictionary<Guid, string> _names = new() { [PlanVersionBuilder.MemberId] = "Asha" };
    private readonly PlanContent _content = PlanVersionBuilder.First().Content;

    [Fact]
    public void Without_a_filter_every_node_is_shown_and_none_is_context()
    {
        IReadOnlyList<PlanEpicNodeResponse> epics = Build(PlanBreakdownFilter.None);

        epics.Select(epic => epic.EpicId).ShouldBe(["E1", "E2"]);
        epics.ShouldAllBe(epic => !epic.IsContext && epic.Stories.All(story => !story.IsContext));
    }

    [Fact]
    public void A_status_filter_keeps_the_ancestors_as_context_and_leaves_out_nodes_without_a_match()
    {
        IReadOnlyList<PlanEpicNodeResponse> epics = Build(new PlanBreakdownFilter(null, null, null, PlanTaskStatus.SkillGap));

        PlanEpicNodeResponse epic = epics.ShouldHaveSingleItem();
        epic.EpicId.ShouldBe("E1");
        epic.IsContext.ShouldBeTrue();
        epic.Rollup.ShouldBe(new PlanRollupResponse(1, 10m, 0m, 0m, 10m, 0, 1));
        PlanStoryNodeResponse story = epic.Stories.ShouldHaveSingleItem();
        story.IsContext.ShouldBeTrue();
        story.TaskIds.ShouldBe(["T2"]);
    }

    [Fact]
    public void The_owner_is_shown_whatever_the_filter_and_counts_as_a_person_without_hours()
    {
        IReadOnlyList<PlanEpicNodeResponse> epics = Build(new PlanBreakdownFilter(null, null, null, PlanTaskStatus.SkillGap));

        PlanStoryNodeResponse story = epics.Single().Stories.Single();
        story.Owner.ShouldBe(new StoryOwnerResponse(PlanVersionBuilder.MemberId, "Asha", 20m));
        story.People.ShouldHaveSingleItem().ShouldBe(new NodePersonResponse(PlanVersionBuilder.MemberId, "Asha", 0m, 1));
        epics.Single().People.ShouldHaveSingleItem().OwnedStoryCount.ShouldBe(1);
    }

    [Fact]
    public void A_text_that_matches_an_epic_takes_in_its_tasks_and_that_epic_is_not_context()
    {
        IReadOnlyList<PlanEpicNodeResponse> epics = Build(new PlanBreakdownFilter("invoicing", null, null, null));

        PlanEpicNodeResponse epic = epics.ShouldHaveSingleItem();
        epic.IsContext.ShouldBeFalse();
        epic.Stories.Single().IsContext.ShouldBeTrue();
        epic.Rollup.TaskCount.ShouldBe(2);
    }

    [Fact]
    public void The_assignee_filter_matches_task_assignees_not_an_owner()
    {
        Build(new PlanBreakdownFilter(null, Guid.NewGuid(), null, null)).ShouldBeEmpty();
        Build(new PlanBreakdownFilter(null, PlanVersionBuilder.MemberId, null, null)).Single().Rollup.TaskCount.ShouldBe(1);
    }

    [Fact]
    public void Stories_and_tasks_are_in_numeric_order()
    {
        PlanContent content = _content with
        {
            Stories = [new PlanStory("S1.10", "E1", "Tenth", null), new PlanStory("S1.2", "E1", "Second", null)],
            Tasks =
            [
                PlanVersionBuilder.Task("T10", 1m, "Backend", "S1.2"),
                PlanVersionBuilder.Task("T9", 1m, "Backend", "S1.2"),
                PlanVersionBuilder.Task("T11", 1m, "Backend", "S1.10"),
            ],
            Allocation = _content.Allocation with { StoryOwners = [] },
        };

        PlanEpicNodeResponse epic = PlanBreakdownBuilder.Build(content, Classify(content), PlanBreakdownFilter.None, _names).Single();

        epic.Stories.Select(story => story.StoryId).ShouldBe(["S1.2", "S1.10"]);
        epic.Stories[0].TaskIds.ShouldBe(["T9", "T10"]);
    }

    private IReadOnlyList<PlanEpicNodeResponse> Build(PlanBreakdownFilter filter) =>
        PlanBreakdownBuilder.Build(_content, Classify(_content), filter, _names);

    private static List<ClassifiedTask> Classify(PlanContent content) =>
        [.. content.Tasks.Select(task => TaskStatusClassifier.Classify(task, content.Allocation))];
}
