using PlanForge.Agents.Tasks;
using static PlanForge.Agents.Tests.TestData.TaskBuilder;

namespace PlanForge.Agents.Tests.Tasks;

public sealed class PlanHierarchyValidatorTests
{
    private static FlatEpic E(string key) => new(key);

    private static FlatStory S(string key, string epic) => new(key, epic);

    private static FlatTask T(string key, string story, params string[] dependsOn) => new(key, story, dependsOn);

    private static PlanHierarchyCheck Check(FlatEpic[] epics, FlatStory[] stories, FlatTask[] tasks) =>
        PlanHierarchyValidator.Check(new FlatHierarchy(epics, stories, tasks));

    [Fact]
    public void A_well_formed_tree_is_valid()
    {
        Check([E("e")], [S("s", "e")], [T("a", "s"), T("b", "s", "a")]).Valid.ShouldBeTrue();
    }

    [Fact]
    public void The_same_task_key_twice_in_one_story_is_a_duplicate_not_a_task_in_several_stories()
    {
        PlanHierarchyCheck check = Check([E("e")], [S("s", "e")], [T("a", "s"), T("a", "s")]);

        check.DuplicateKeys.ShouldBe(["a"]);
        check.TasksInSeveralStories.ShouldBeEmpty();
    }

    [Fact]
    public void The_same_task_key_in_two_stories_is_one_task_in_several_stories()
    {
        PlanHierarchyCheck check = Check([E("e")], [S("s1", "e"), S("s2", "e")], [T("a", "s1"), T("a", "s2")]);

        check.TasksInSeveralStories.ShouldHaveSingleItem().StoryKeys.ShouldBe(["s1", "s2"]);
        check.DuplicateKeys.ShouldBeEmpty();
    }

    [Fact]
    public void Blank_keys_are_not_reported_as_duplicates()
    {
        Check([E(""), E("")], [S("", ""), S("", "")], [T("", ""), T("", "")]).DuplicateKeys.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(1, 1, 1, true)]
    [InlineData(12, 12, 12, true)]
    [InlineData(13, 13, 13, false)]
    [InlineData(0, 0, 0, false)]
    public void Counts_are_limited_to_the_epic_story_and_task_maximums(int epics, int stories, int tasks, bool valid)
    {
        FlatEpic[] flatEpics = [.. Enumerable.Range(1, epics).Select(number => E($"e{number}"))];
        FlatStory[] flatStories = [.. Enumerable.Range(1, stories).Select(number => S($"s{number}", $"e{number}"))];
        FlatTask[] flatTasks = [.. Enumerable.Range(1, tasks).Select(number => T($"t{number}", $"s{number}"))];

        Check(flatEpics, flatStories, flatTasks).Valid.ShouldBe(valid);
    }

    [Fact]
    public void Several_rules_broken_at_once_are_all_reported()
    {
        PlanHierarchyCheck check = Check([E("e1"), E("e2")], [S("s1", "e1"), S("s2", "e1")], [T("a", "s1", "ghost"), T("b", "s1", "c"), T("c", "s1", "b")]);

        check.EmptyEpics.ShouldBe(["e2"]);
        check.EmptyStories.ShouldBe(["s2"]);
        check.UnknownDependencies.ShouldHaveSingleItem();
        check.Cycles.ShouldNotBeEmpty();
        check.Valid.ShouldBeFalse();
    }

    [Fact]
    public void Flattening_a_proposal_lists_items_depth_first_with_parent_keys()
    {
        FlatHierarchy flat = PlanHierarchyFlattener.Flatten(Tree(
            Epic(" a ", Story("a1", Proposed("t1")), Story("a2", Proposed("t2", dependsOn: " t1 "))),
            Epic("b", Story("b1", Proposed("t3")))));

        flat.Epics.Select(epic => epic.Key).ShouldBe(["a", "b"]);
        flat.Stories.Select(story => (story.Key, story.EpicKey)).ShouldBe([("a1", "a"), ("a2", "a"), ("b1", "b")]);
        flat.Tasks.Select(task => (task.Key, task.StoryKey)).ShouldBe([("t1", "a1"), ("t2", "a2"), ("t3", "b1")]);
        flat.Tasks[1].DependsOn.ShouldBe(["t1"]);
    }
}
