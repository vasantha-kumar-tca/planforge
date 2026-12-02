using System.Text.Json;
using Microsoft.Extensions.AI;
using ReqMapper.Agents.Tasks;
using ReqMapper.Agents.Tools;
using static ReqMapper.Agents.Tests.TestData.TaskBuilder;

namespace ReqMapper.Agents.Tests.Tools;

public sealed class TaskToolsTests
{
    private static TaskDependencyArgument Task(string key, params string[] dependsOn) => new(key, dependsOn);

    [Fact]
    public void A_valid_draft_is_reported_valid()
    {
        TaskGraphCheck check = ValidateTaskGraphTool.Validate([Task("a"), Task("b", "a")]).ShouldBeOfType<TaskGraphCheck>();

        check.Valid.ShouldBeTrue();
    }

    [Fact]
    public void A_draft_with_a_cycle_and_an_unknown_dependency_reports_both()
    {
        TaskGraphCheck check = ValidateTaskGraphTool.Validate([Task("a", "b"), Task("b", "a", "ghost")]).ShouldBeOfType<TaskGraphCheck>();

        check.Valid.ShouldBeFalse();
        check.Cycles.ShouldNotBeEmpty();
        check.UnknownDependencies.ShouldHaveSingleItem().DependsOn.ShouldBe("ghost");
    }

    [Fact]
    public void A_task_without_a_dependency_list_has_no_dependencies()
    {
        ValidateTaskGraphTool.Validate([new TaskDependencyArgument("a", null)]).ShouldBeOfType<TaskGraphCheck>().Valid.ShouldBeTrue();
    }

    [Fact]
    public void No_tasks_returns_an_error_result_not_an_exception()
    {
        ValidateTaskGraphTool.Validate(null).ShouldBeOfType<ToolError>().Error.ShouldContain("at least one");
        ValidateTaskGraphTool.Validate([]).ShouldBeOfType<ToolError>();
    }

    [Fact]
    public void Too_many_tasks_return_an_error_result()
    {
        TaskDependencyArgument[] tasks = [.. Enumerable.Range(1, 61).Select(number => Task($"k{number}"))];

        ValidateTaskGraphTool.Validate(tasks).ShouldBeOfType<ToolError>().Error.ShouldContain("60");
    }

    [Fact]
    public void A_task_with_a_blank_key_returns_an_error_result()
    {
        ValidateTaskGraphTool.Validate([Task(" ")]).ShouldBeOfType<ToolError>().Error.ShouldContain("taskKey");
    }

    [Theory]
    [InlineData("""[{"taskKey":null,"dependsOn":[]}]""")]
    [InlineData("""[{"dependsOn":[]}]""")]
    [InlineData("""[null]""")]
    public void A_null_key_or_null_task_returns_an_error_result_not_an_exception(string tasksJson)
    {
        IReadOnlyList<TaskDependencyArgument> tasks = JsonSerializer.Deserialize<List<TaskDependencyArgument>>(tasksJson, JsonSerializerOptions.Web).ShouldNotBeNull();

        ValidateTaskGraphTool.Validate(tasks).ShouldBeOfType<ToolError>().Error.ShouldContain("taskKey");
    }

    [Theory]
    [InlineData("""[{"taskKey":"a","dependsOn":[null]}]""")]
    [InlineData("""[{"taskKey":"a","dependsOn":[" "]}]""")]
    public void A_null_or_blank_dependency_returns_an_error_result_not_an_exception(string tasksJson)
    {
        IReadOnlyList<TaskDependencyArgument> tasks = JsonSerializer.Deserialize<List<TaskDependencyArgument>>(tasksJson, JsonSerializerOptions.Web).ShouldNotBeNull();

        ValidateTaskGraphTool.Validate(tasks).ShouldBeOfType<ToolError>().Error.ShouldContain("dependsOn");
    }

    [Fact]
    public async Task The_model_can_call_validate_task_graph_with_json_arguments()
    {
        AIFunction tool = ValidateTaskGraphTool.Create();
        string json = """{"tasks":[{"taskKey":"a","dependsOn":["b"]},{"taskKey":"b","dependsOn":["a"]}]}""";
        var arguments = new AIFunctionArguments(JsonSerializer.Deserialize<Dictionary<string, object?>>(json));

        object? result = await tool.InvokeAsync(arguments, TestContext.Current.CancellationToken);

        JsonSerializer.Serialize(result).ShouldContain("cycles");
        tool.Name.ShouldBe("validate_task_graph");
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
