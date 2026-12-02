using System.Text.Json;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Agents.TaskDecomposer;
using ReqMapper.Agents.Tasks;
using ReqMapper.Agents.Tests.TestDoubles;
using static ReqMapper.Agents.Tests.TestData.TaskBuilder;

namespace ReqMapper.Agents.Tests.Tasks;

public sealed class TaskBreakdownVerifierTests
{
    private static IReadOnlyList<string> ErrorsOf(params ProposedTask[] tasks) => Verify(tasks).Errors;

    [Fact]
    public void A_valid_proposal_becomes_plan_tasks_with_ids_assigned_in_proposal_order()
    {
        TaskBreakdownVerification result = Verify(Proposed("db"), Proposed("api", dependsOn: "db"), Proposed("ui", "Frontend", "React", dependsOn: ["api"]));

        IReadOnlyList<PlanTask> tasks = result.Tasks.ShouldNotBeNull();
        tasks.Select(task => task.TaskId).ShouldBe(["T1", "T2", "T3"]);
        tasks[1].DependsOn.ShouldBe(["T1"]);
        tasks[2].DependsOn.ShouldBe(["T2"]);
        result.Errors.ShouldBeEmpty();
    }

    [Fact]
    public void The_skill_and_layer_are_normalised_to_the_vocabulary_and_blueprint_spelling()
    {
        PlanTask task = Verify(Proposed("ui", " frontend ", " react ")).Tasks.ShouldNotBeNull().ShouldHaveSingleItem();

        task.Layer.ShouldBe("Frontend");
        task.SkillName.ShouldBe("React");
        task.SkillKey.ShouldBe("REACT");
    }

    [Fact]
    public void A_task_that_depends_on_another_twice_depends_on_it_once()
    {
        PlanTask second = Verify(Proposed("a"), Proposed("b", dependsOn: ["a", "a"])).Tasks.ShouldNotBeNull()[1];

        second.DependsOn.ShouldBe(["T1"]);
    }

    [Theory]
    [InlineData("""["a",null]""")]
    [InlineData("""["a"," "]""")]
    public void A_null_or_blank_dependency_is_rejected_naming_the_task_without_an_exception(string dependsOnJson)
    {
        ProposedTask second = Proposed("b") with { DependsOn = JsonSerializer.Deserialize<List<string>>(dependsOnJson).ShouldNotBeNull() };

        TaskBreakdownVerification result = Verify(Proposed("a"), second);

        result.Tasks.ShouldBeNull();
        result.Errors.ShouldHaveSingleItem().ShouldContain("Task 2 ('b')");
    }

    [Theory]
    [InlineData("taskKey", "null", "task key")]
    [InlineData("taskKey", "\"  \"", "task key")]
    [InlineData("title", "null", "title")]
    [InlineData("title", "\"  \"", "title")]
    [InlineData("layer", "null", "layer")]
    [InlineData("layer", "\"  \"", "layer")]
    [InlineData("skillName", "null", "skill")]
    [InlineData("skillName", "\"  \"", "skill")]
    public void A_null_or_blank_text_field_is_rejected_naming_the_task_and_field_without_an_exception(string field, string jsonValue, string fieldLabel)
    {
        TaskBreakdownProposal proposal = JsonSerializer.Deserialize<TaskBreakdownProposal>(TaskBreakdownAnswers.SingleTaskWith(field, jsonValue), JsonSerializerOptions.Web).ShouldNotBeNull();

        TaskBreakdownVerification result = TaskBreakdownVerifier.Verify(proposal, TestData.TaskBuilder.Blueprint, Vocabulary, Policy);

        result.Tasks.ShouldBeNull();
        result.Errors.ShouldContain(error => error.Contains("Task 1") && error.Contains($"null or blank {fieldLabel}"));
    }

    [Fact]
    public void A_null_dependency_list_means_no_dependencies()
    {
        TaskBreakdownProposal proposal = JsonSerializer.Deserialize<TaskBreakdownProposal>(TaskBreakdownAnswers.SingleTaskWith("dependsOn", "null"), JsonSerializerOptions.Web).ShouldNotBeNull();

        TaskBreakdownVerification result = TaskBreakdownVerifier.Verify(proposal, TestData.TaskBuilder.Blueprint, Vocabulary, Policy);

        result.Tasks.ShouldNotBeNull().ShouldHaveSingleItem().DependsOn.ShouldBeEmpty();
    }

    [Fact]
    public void A_proposal_without_tasks_is_rejected()
    {
        ErrorsOf().ShouldHaveSingleItem().ShouldContain("between 1 and 60");
    }

    [Fact]
    public void A_proposal_with_sixty_tasks_is_accepted_and_with_sixty_one_is_rejected()
    {
        ProposedTask[] Many(int count) => [.. Enumerable.Range(1, count).Select(number => Proposed($"k{number}"))];

        Verify(Many(60)).IsValid.ShouldBeTrue();
        ErrorsOf(Many(61)).ShouldHaveSingleItem().ShouldContain("61 tasks");
    }

    [Fact]
    public void A_task_key_used_twice_is_rejected()
    {
        ErrorsOf(Proposed("a"), Proposed("a")).ShouldContain(error => error.Contains("'a'") && error.Contains("more than one"));
    }

    [Fact]
    public void An_empty_task_key_is_rejected()
    {
        ErrorsOf(Proposed("  ")).ShouldContain(error => error.Contains("blank task key"));
    }

    [Fact]
    public void A_title_that_is_empty_is_rejected()
    {
        ErrorsOf(Proposed("a") with { Title = "  " }).ShouldContain(error => error.Contains("title"));
    }

    [Theory]
    [InlineData(200, true)]
    [InlineData(201, false)]
    public void A_title_of_at_most_200_characters_is_accepted(int length, bool accepted)
    {
        Verify(Proposed("a") with { Title = new string('x', length) }).IsValid.ShouldBe(accepted);
    }

    [Fact]
    public void A_layer_that_is_not_in_the_blueprint_is_rejected()
    {
        ErrorsOf(Proposed("a", "Messaging")).ShouldContain(error => error.Contains("Messaging") && error.Contains("not a layer"));
    }

    [Fact]
    public void A_skill_outside_the_vocabulary_is_rejected()
    {
        ErrorsOf(Proposed("a", skill: "Cobol")).ShouldContain(error => error.Contains("Cobol") && error.Contains("vocabulary"));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(5, true)]
    [InlineData(0, false)]
    [InlineData(6, false)]
    [InlineData(-1, false)]
    public void A_minimum_proficiency_from_one_to_five_is_accepted(int proficiency, bool accepted)
    {
        Verify(Proposed("a", proficiency: proficiency)).IsValid.ShouldBe(accepted);
    }

    [Theory]
    [InlineData(0.01, true)]
    [InlineData(80, true)]
    [InlineData(80.01, false)]
    [InlineData(0, false)]
    [InlineData(-5, false)]
    public void An_estimate_above_zero_and_within_the_policy_maximum_is_accepted(double hours, bool accepted)
    {
        Verify(Proposed("a", hours: (decimal)hours)).IsValid.ShouldBe(accepted);
    }

    [Theory]
    [InlineData("12.5", true)]
    [InlineData("12.25", true)]
    [InlineData("12.250", true)]
    [InlineData("12.255", false)]
    public void An_estimate_has_at_most_two_decimals(string hours, bool accepted)
    {
        Verify(Proposed("a", hours: decimal.Parse(hours, System.Globalization.CultureInfo.InvariantCulture))).IsValid.ShouldBe(accepted);
    }

    [Fact]
    public void A_dependency_on_a_task_that_does_not_exist_is_rejected()
    {
        ErrorsOf(Proposed("a", dependsOn: "ghost")).ShouldContain(error => error.Contains("ghost"));
    }

    [Fact]
    public void A_dependency_cycle_is_rejected_with_its_path()
    {
        ErrorsOf(Proposed("a", dependsOn: "b"), Proposed("b", dependsOn: "a")).ShouldContain(error => error.Contains("a -> b -> a"));
    }

    [Fact]
    public void Every_problem_is_reported_in_one_round_so_one_repair_can_fix_them_all()
    {
        IReadOnlyList<string> errors = ErrorsOf(Proposed("a", "Messaging", "Cobol", 9, 0m), Proposed("b", dependsOn: "ghost"));

        errors.Count.ShouldBeGreaterThanOrEqualTo(5);
    }

    [Fact]
    public void A_rejected_proposal_yields_no_tasks()
    {
        Verify(Proposed("a", skill: "Cobol")).Tasks.ShouldBeNull();
    }
}
