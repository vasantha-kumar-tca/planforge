using System.Text.Json;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Agents.TaskDecomposer;
using PlanForge.Agents.Tasks;
using PlanForge.Agents.Tests.TestDoubles;
using static PlanForge.Agents.Tests.TestData.TaskBuilder;

namespace PlanForge.Agents.Tests.Tasks;

public sealed class PlanHierarchyVerifierTests
{
    private static IReadOnlyList<string> ErrorsOf(params ProposedTask[] tasks) => Verify(tasks).Errors;

    [Fact]
    public void A_valid_proposal_becomes_plan_tasks_with_ids_assigned_in_proposal_order()
    {
        PlanHierarchyVerification result = Verify(Proposed("db"), Proposed("api", dependsOn: "db"), Proposed("ui", "Frontend", "React", dependsOn: ["api"]));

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

        PlanHierarchyVerification result = Verify(Proposed("a"), second);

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
        PlanHierarchyProposal proposal = JsonSerializer.Deserialize<PlanHierarchyProposal>(TaskBreakdownAnswers.SingleTaskWith(field, jsonValue), JsonSerializerOptions.Web).ShouldNotBeNull();

        PlanHierarchyVerification result = PlanHierarchyVerifier.Verify(proposal, TestData.TaskBuilder.Blueprint, Vocabulary, Policy);

        result.Tasks.ShouldBeNull();
        result.Errors.ShouldContain(error => error.Contains("Task 1") && error.Contains($"null or blank {fieldLabel}"));
    }

    [Fact]
    public void A_null_dependency_list_means_no_dependencies()
    {
        PlanHierarchyProposal proposal = JsonSerializer.Deserialize<PlanHierarchyProposal>(TaskBreakdownAnswers.SingleTaskWith("dependsOn", "null"), JsonSerializerOptions.Web).ShouldNotBeNull();

        PlanHierarchyVerification result = PlanHierarchyVerifier.Verify(proposal, TestData.TaskBuilder.Blueprint, Vocabulary, Policy);

        result.Tasks.ShouldNotBeNull().ShouldHaveSingleItem().DependsOn.ShouldBeEmpty();
    }

    [Fact]
    public void A_proposal_without_epics_is_rejected()
    {
        VerifyTree().Errors.ShouldContain(error => error.Contains("0 epics"));
    }

    [Fact]
    public void A_story_without_a_task_and_an_epic_without_a_story_are_rejected_naming_them()
    {
        IReadOnlyList<string> errors = VerifyTree(Epic("e1", Story("s1", Proposed("a"))), Epic("e2"), Epic("e3", Story("s3"))).Errors;

        errors.ShouldContain(error => error.Contains("epic 'e2'") && error.Contains("no story"));
        errors.ShouldContain(error => error.Contains("story 's3'") && error.Contains("no task"));
    }

    [Fact]
    public void A_proposal_with_sixty_tasks_is_accepted_and_with_sixty_one_is_rejected()
    {
        ProposedTask[] Many(int count) => [.. Enumerable.Range(1, count).Select(number => Proposed($"k{number}"))];
        PlanHierarchyVerification InStories(int count) =>
            VerifyTree(Epic("e1", [.. Many(count).Chunk(2).Select((chunk, index) => Story($"s{index}", chunk))]));

        InStories(60).IsValid.ShouldBeTrue();
        InStories(61).Errors.ShouldContain(error => error.Contains("61 tasks"));
    }

    [Fact]
    public void Twelve_epics_are_accepted_and_thirteen_are_rejected()
    {
        ProposedEpic[] Epics(int count) => [.. Enumerable.Range(1, count).Select(number => Epic($"e{number}", Story($"s{number}", Proposed($"k{number}"))))];

        VerifyTree(Epics(12)).IsValid.ShouldBeTrue();
        VerifyTree(Epics(13)).Errors.ShouldContain(error => error.Contains("13 epics"));
    }

    [Fact]
    public void Forty_stories_are_accepted_and_forty_one_are_rejected()
    {
        ProposedEpic Stories(int count) => Epic("e", [.. Enumerable.Range(1, count).Select(number => Story($"s{number}", Proposed($"k{number}")))]);

        VerifyTree(Stories(40)).IsValid.ShouldBeTrue();
        VerifyTree(Stories(41)).Errors.ShouldContain(error => error.Contains("41 stories"));
    }

    [Fact]
    public void Ids_are_assigned_depth_first_with_stories_numbered_inside_their_epic()
    {
        PlanHierarchyVerification result = VerifyTree(
            Epic("a", Story("a1", Proposed("t1")), Story("a2", Proposed("t2"))),
            Epic("b", Story("b1", Proposed("t3", dependsOn: "t1"))));

        result.Epics.Select(epic => epic.EpicId).ShouldBe(["E1", "E2"]);
        result.Stories.Select(story => (story.StoryId, story.EpicId)).ShouldBe([("S1.1", "E1"), ("S1.2", "E1"), ("S2.1", "E2")]);
        IReadOnlyList<PlanTask> tasks = result.Tasks.ShouldNotBeNull();
        tasks.Select(task => (task.TaskId, task.StoryId)).ShouldBe([("T1", "S1.1"), ("T2", "S1.2"), ("T3", "S2.1")]);
        tasks[2].DependsOn.ShouldBe(["T1"]);
    }

    [Fact]
    public void Titles_and_descriptions_are_kept_and_a_blank_description_becomes_null()
    {
        ProposedEpic epic = new("e", " Identity ", " Who signs in. ", [new ProposedStory("s", "Sign in", "  ", [Proposed("a")])]);

        PlanHierarchyVerification result = VerifyTree(epic);

        PlanEpic kept = result.Epics.ShouldHaveSingleItem();
        (kept.Title, kept.Description).ShouldBe(("Identity", "Who signs in."));
        result.Stories.ShouldHaveSingleItem().Description.ShouldBeNull();
    }

    [Theory]
    [InlineData(300, true)]
    [InlineData(301, false)]
    public void An_epic_description_of_at_most_300_characters_is_accepted(int length, bool accepted)
    {
        ProposedEpic epic = new("e", "E", new string('x', length), [Story("s", Proposed("a"))]);

        VerifyTree(epic).IsValid.ShouldBe(accepted);
    }

    [Theory]
    [InlineData(200, true)]
    [InlineData(201, false)]
    public void A_story_title_of_at_most_200_characters_is_accepted(int length, bool accepted)
    {
        ProposedEpic epic = Epic("e", new ProposedStory("s", new string('x', length), null, [Proposed("a")]));

        VerifyTree(epic).IsValid.ShouldBe(accepted);
    }

    [Fact]
    public void A_blank_epic_or_story_title_or_key_is_rejected()
    {
        ProposedEpic epic = new(" ", " ", null, [new ProposedStory(" ", " ", null, [Proposed("a")])]);

        IReadOnlyList<string> errors = VerifyTree(epic).Errors;

        errors.ShouldContain(error => error.Contains("Epic 1") && error.Contains("blank key"));
        errors.ShouldContain(error => error.Contains("Epic 1") && error.Contains("blank title"));
        errors.ShouldContain(error => error.Contains("Story S1.1") && error.Contains("blank key"));
        errors.ShouldContain(error => error.Contains("Story S1.1") && error.Contains("blank title"));
    }

    [Fact]
    public void A_task_in_two_stories_and_an_empty_story_are_both_reported_in_one_round()
    {
        PlanHierarchyProposal proposal = System.Text.Json.JsonSerializer.Deserialize<PlanHierarchyProposal>(
            TaskBreakdownAnswers.TaskInTwoStoriesAndAnEmptyStory, JsonSerializerOptions.Web).ShouldNotBeNull();

        PlanHierarchyVerification result = PlanHierarchyVerifier.Verify(proposal, TestData.TaskBuilder.Blueprint, Vocabulary, Policy);

        result.Tasks.ShouldBeNull();
        result.Errors.ShouldContain(error => error.Contains("'infra'") && error.Contains("more than one story"));
        result.Errors.ShouldContain(error => error.Contains("story 's3'") && error.Contains("no task"));
    }

    [Fact]
    public void A_story_key_used_in_two_epics_is_rejected()
    {
        VerifyTree(Epic("e1", Story("s", Proposed("a"))), Epic("e2", Story("s", Proposed("b")))).Errors
            .ShouldContain(error => error.Contains("'s'") && error.Contains("more than once"));
    }

    [Fact]
    public void A_dependency_may_name_a_task_in_another_story_and_epic()
    {
        PlanHierarchyVerification result = VerifyTree(
            Epic("e1", Story("s1", Proposed("a"))),
            Epic("e2", Story("s2", Proposed("b", dependsOn: "a"))));

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void A_missing_epic_story_or_task_is_reported_without_an_exception()
    {
        PlanHierarchyProposal proposal = System.Text.Json.JsonSerializer.Deserialize<PlanHierarchyProposal>(
            """{"epics":[null,{"epicKey":"e","title":"E","description":null,"stories":[null,{"storyKey":"s","title":"S","description":null,"tasks":[null]}]}]}""",
            JsonSerializerOptions.Web).ShouldNotBeNull();

        PlanHierarchyVerification result = PlanHierarchyVerifier.Verify(proposal, TestData.TaskBuilder.Blueprint, Vocabulary, Policy);

        result.Errors.ShouldContain("Epic 1 is missing.");
        result.Errors.ShouldContain("Story 2.1 is missing.");
        result.Errors.ShouldContain("Task 1 is missing.");
    }

    [Fact]
    public void A_task_key_used_twice_is_rejected()
    {
        ErrorsOf(Proposed("a"), Proposed("a")).ShouldContain(error => error.Contains("'a'") && error.Contains("more than once"));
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
