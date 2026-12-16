using System.Text.Json;
using Microsoft.Extensions.AI;
using PlanForge.Agents.Tasks;
using PlanForge.Agents.Tools;
using static PlanForge.Agents.Tests.TestData.TaskBuilder;

namespace PlanForge.Agents.Tests.Tools;

public sealed class TaskToolsTests
{
    private static TaskDependencyArgument Task(string key, params string[] dependsOn) => new(key, dependsOn);

    private static StoryArgument Story(string key, params TaskDependencyArgument[] tasks) => new(key, tasks);

    private static EpicArgument Epic(string key, params StoryArgument[] stories) => new(key, stories);

    private static PlanHierarchyCheck Check(params EpicArgument[] epics) => ValidatePlanHierarchyTool.Validate(epics).ShouldBeOfType<PlanHierarchyCheck>();

    [Fact]
    public void A_valid_draft_is_reported_valid()
    {
        Check(Epic("e", Story("s1", Task("a")), Story("s2", Task("b", "a")))).Valid.ShouldBeTrue();
    }

    [Fact]
    public void A_task_in_two_stories_is_reported_with_both_stories()
    {
        PlanHierarchyCheck check = Check(Epic("e", Story("s1", Task("a")), Story("s2", Task("a"))));

        check.Valid.ShouldBeFalse();
        TaskInSeveralStories finding = check.TasksInSeveralStories.ShouldHaveSingleItem();
        finding.TaskKey.ShouldBe("a");
        finding.StoryKeys.ShouldBe(["s1", "s2"]);
    }

    [Fact]
    public void An_empty_story_and_an_empty_epic_are_reported()
    {
        PlanHierarchyCheck check = Check(Epic("e1", Story("s1")), Epic("e2"));

        check.EmptyStories.ShouldBe(["s1"]);
        check.EmptyEpics.ShouldBe(["e2"]);
    }

    [Fact]
    public void A_duplicate_epic_story_or_task_key_is_reported()
    {
        PlanHierarchyCheck check = Check(Epic("e", Story("s", Task("a"), Task("a"))), Epic("e", Story("s2", Task("b"))), Epic("e3", Story("s2", Task("c"))));

        check.DuplicateKeys.ShouldBe(["e", "s2", "a"], ignoreOrder: true);
    }

    [Fact]
    public void A_draft_with_a_cycle_and_an_unknown_dependency_reports_both()
    {
        PlanHierarchyCheck check = Check(Epic("e", Story("s", Task("a", "b"), Task("b", "a", "ghost"))));

        check.Valid.ShouldBeFalse();
        check.Cycles.ShouldNotBeEmpty();
        check.UnknownDependencies.ShouldHaveSingleItem().DependsOn.ShouldBe("ghost");
    }

    [Fact]
    public void A_task_without_a_dependency_list_has_no_dependencies()
    {
        Check(Epic("e", Story("s", new TaskDependencyArgument("a", null)))).Valid.ShouldBeTrue();
    }

    [Fact]
    public void Too_many_tasks_are_reported_as_over_the_limit()
    {
        TaskDependencyArgument[] tasks = [.. Enumerable.Range(1, 61).Select(number => Task($"k{number}"))];

        Check(Epic("e", Story("s", tasks))).OverLimits.ShouldHaveSingleItem().ShouldContain("61 tasks");
    }

    [Fact]
    public void No_epics_returns_an_error_result_not_an_exception()
    {
        ValidatePlanHierarchyTool.Validate(null).ShouldBeOfType<ToolError>().Error.ShouldContain("at least one");
        ValidatePlanHierarchyTool.Validate([]).ShouldBeOfType<ToolError>();
    }

    [Theory]
    [InlineData("""[{"epicKey":" ","stories":[]}]""", "epicKey")]
    [InlineData("""[{"stories":[]}]""", "epicKey")]
    [InlineData("""[null]""", "epicKey")]
    [InlineData("""[{"epicKey":"e","stories":[{"tasks":[]}]}]""", "storyKey")]
    [InlineData("""[{"epicKey":"e","stories":[null]}]""", "storyKey")]
    [InlineData("""[{"epicKey":"e","stories":[{"storyKey":"s","tasks":[{"dependsOn":[]}]}]}]""", "taskKey")]
    [InlineData("""[{"epicKey":"e","stories":[{"storyKey":"s","tasks":[null]}]}]""", "taskKey")]
    [InlineData("""[{"epicKey":"e","stories":[{"storyKey":"s","tasks":[{"taskKey":"a","dependsOn":[null]}]}]}]""", "dependsOn")]
    [InlineData("""[{"epicKey":"e","stories":[{"storyKey":"s","tasks":[{"taskKey":"a","dependsOn":[" "]}]}]}]""", "dependsOn")]
    public void An_unusable_argument_returns_an_error_result_naming_the_rule_not_an_exception(string epicsJson, string rule)
    {
        IReadOnlyList<EpicArgument> epics = JsonSerializer.Deserialize<List<EpicArgument>>(epicsJson, JsonSerializerOptions.Web).ShouldNotBeNull();

        ValidatePlanHierarchyTool.Validate(epics).ShouldBeOfType<ToolError>().Error.ShouldContain(rule);
    }

    [Fact]
    public async Task The_model_can_call_validate_plan_hierarchy_with_json_arguments()
    {
        AIFunction tool = ValidatePlanHierarchyTool.Create();
        string json = """{"epics":[{"epicKey":"e","stories":[{"storyKey":"s","tasks":[{"taskKey":"a","dependsOn":["b"]},{"taskKey":"b","dependsOn":["a"]}]}]}]}""";
        var arguments = new AIFunctionArguments(JsonSerializer.Deserialize<Dictionary<string, object?>>(json));

        object? result = await tool.InvokeAsync(arguments, TestContext.Current.CancellationToken);

        JsonSerializer.Serialize(result).ShouldContain("cycles");
        tool.Name.ShouldBe("validate_plan_hierarchy");
    }

    [Fact]
    public async Task The_vocabulary_tool_lists_the_allowed_skills()
    {
        AIFunction tool = ListSkillVocabularyTool.Create(Vocabulary);

        object? result = await tool.InvokeAsync(new AIFunctionArguments(), TestContext.Current.CancellationToken);

        string text = JsonSerializer.Serialize(result);
        text.ShouldContain("REACT");
        text.ShouldContain("ANGULAR");
        tool.Name.ShouldBe("list_skill_vocabulary");
    }
}
