using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PlanForge.Api.IntegrationTests.Planning;
using static PlanForge.Api.IntegrationTests.Projects.ProjectApiCalls;

namespace PlanForge.Api.IntegrationTests.Plans;

/// <summary>
/// The plan hierarchy from the outside, end to end: a document goes through the real planning workflow with a scripted model,
/// the approved blueprint is decomposed into epics, stories and tasks, C# checks and allocates them, the plan is saved as version 1,
/// and the API reads it back. Cases already covered by the workflow tests (one repair round, a retry, cycles) and by
/// <see cref="PlanVersionEndpointsTests"/> (filter binding, ProblemDetails, estimate edits) are not repeated here.
/// </summary>
public sealed class PlanHierarchyWorkflowTests(PlanForgeApiFactory factory) : IClassFixture<PlanForgeApiFactory>
{
    private const string Document = $"# Platform\n\n{ScriptedPlanningChatClient.MandateSentence}\n";

    private static readonly TimeSpan _runTimeout = TimeSpan.FromSeconds(30);

    private const string GoTask =
        """{"taskKey":"api","title":"Invoice API","layer":"Backend","skillName":"Go","minimumProficiency":3,"estimatedHours":20,"dependsOn":[]}""";

    private const string CSharpTask =
        """{"taskKey":"rules","title":"Pricing rules","layer":"Backend","skillName":"C#","minimumProficiency":5,"estimatedHours":10,"dependsOn":[]}""";

    private const string AzureTask =
        """{"taskKey":"cloud","title":"Provision the hosting","layer":"Hosting","skillName":"Azure","minimumProficiency":4,"estimatedHours":16,"dependsOn":["api"]}""";

    private const string DockerTask =
        """{"taskKey":"images","title":"Build container images","layer":"Hosting","skillName":"Docker","minimumProficiency":5,"estimatedHours":8,"dependsOn":[]}""";

    /// <summary>
    /// Two epics and three stories. Only the Go task has nobody to do it (the sample team has no Go); the C# task fits one person,
    /// and the Azure and Docker tasks fit one person too, who therefore owns both of the stories they are in.
    /// </summary>
    private const string ValidTree =
        $$"""
        {"epics":[
          {"epicKey":"invoicing","title":"Invoicing","description":"Customers are invoiced.","stories":[
            {"storyKey":"service","title":"Invoice service","description":null,"tasks":[{{GoTask}},{{CSharpTask}}]},
            {"storyKey":"hosting","title":"Cloud hosting","description":null,"tasks":[{{AzureTask}}]}
          ]},
          {"epicKey":"containers","title":"Containers","description":null,"stories":[
            {"storyKey":"images","title":"Container images","description":null,"tasks":[{{DockerTask}}]}
          ]}
        ]}
        """;

    /// <summary>The same task in two stories and a story with no task: invalid, however often the model is asked.</summary>
    private const string InvalidTree =
        $$"""
        {"epics":[{"epicKey":"e","title":"E","description":null,"stories":[
          {"storyKey":"s1","title":"S1","description":null,"tasks":[{{GoTask}}]},
          {"storyKey":"s2","title":"S2","description":null,"tasks":[{{GoTask}}]},
          {"storyKey":"s3","title":"S3","description":null,"tasks":[]}
        ]}]}
        """;

    [Fact]
    public async Task A_decomposed_and_allocated_plan_is_saved_and_read_back_as_a_tree_of_epics_stories_and_tasks()
    {
        ScriptedPlanningChatClient model = new(ValidTree);
        using WebApplicationFactory<Program> host = HostWith(model);
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithApprovedBlueprintAsync(client, "Hierarchy tree");

        await WaitUntilStatusAsync(client, projectId, "PlanReady");
        JsonElement plan = await LatestAsync(client, projectId, query: string.Empty);

        plan.GetProperty("number").GetInt32().ShouldBe(1);
        model.DecomposerCalls.ShouldBe(1);
        plan.GetProperty("epics").EnumerateArray().Select(epic => epic.RequiredString("epicId")).ShouldBe(["E1", "E2"]);
        StoriesOf(plan, "E1").Select(story => story.RequiredString("storyId")).ShouldBe(["S1.1", "S1.2"]);
        StoriesOf(plan, "E2").Select(story => story.RequiredString("storyId")).ShouldBe(["S2.1"]);
        StoriesOf(plan, "E1").First().GetProperty("taskIds").EnumerateArray().Select(id => id.GetString()).ShouldBe(["T1", "T2"]);
        plan.GetProperty("tasks").EnumerateArray()
            .Select(task => (task.RequiredString("taskId"), task.RequiredString("storyId"), task.RequiredString("epicId"), task.RequiredString("status")))
            .ShouldBe(
            [
                ("T1", "S1.1", "E1", "SkillGap"),
                ("T2", "S1.1", "E1", "Assigned"),
                ("T3", "S1.2", "E1", "Assigned"),
                ("T4", "S2.1", "E2", "Assigned"),
            ]);
    }

    [Fact]
    public async Task Roll_ups_and_totals_add_up_the_hours_of_the_tasks_by_status_at_every_level()
    {
        using WebApplicationFactory<Program> host = HostWith(new ScriptedPlanningChatClient(ValidTree));
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithApprovedBlueprintAsync(client, "Hierarchy roll-ups");

        await WaitUntilStatusAsync(client, projectId, "PlanReady");
        JsonElement plan = await LatestAsync(client, projectId, query: string.Empty);

        JsonElement totals = plan.GetProperty("totals");
        (totals.GetProperty("epicCount").GetInt32(), totals.GetProperty("storyCount").GetInt32(), totals.GetProperty("taskCount").GetInt32()).ShouldBe((2, 3, 4));
        (totals.GetProperty("estimatedHours").GetDecimal(), totals.GetProperty("assignedHours").GetDecimal(), totals.GetProperty("unassignedHours").GetDecimal(), totals.GetProperty("skillGapHours").GetDecimal())
            .ShouldBe((54m, 34m, 0m, 20m));
        (totals.GetProperty("unassignedTaskCount").GetInt32(), totals.GetProperty("skillGapTaskCount").GetInt32()).ShouldBe((0, 1));
        RollupOf(EpicNode(plan, "E1")).ShouldBe((3, 46m, 26m, 0m, 20m));
        RollupOf(EpicNode(plan, "E2")).ShouldBe((1, 8m, 8m, 0m, 0m));
        RollupOf(StoryNode(plan, "S1.1")).ShouldBe((2, 30m, 10m, 0m, 20m));
        RollupOf(StoryNode(plan, "S1.2")).ShouldBe((1, 16m, 16m, 0m, 0m));
        RollupOf(StoryNode(plan, "S2.1")).ShouldBe((1, 8m, 8m, 0m, 0m));
        plan.GetProperty("charts").GetProperty("hoursByEpic").EnumerateArray()
            .Select(row => (row.RequiredString("key"), row.GetProperty("assignedHours").GetDecimal(), row.GetProperty("skillGapHours").GetDecimal(), row.GetProperty("totalHours").GetDecimal()))
            .ShouldBe([("E1", 26m, 20m, 46m), ("E2", 8m, 0m, 8m)]);
    }

    [Fact]
    public async Task Each_story_is_owned_by_the_person_who_does_its_work_and_a_story_with_no_assigned_task_has_no_owner()
    {
        using WebApplicationFactory<Program> host = HostWith(new ScriptedPlanningChatClient(ValidTree));
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithApprovedBlueprintAsync(client, "Hierarchy owners");

        await WaitUntilStatusAsync(client, projectId, "PlanReady");
        JsonElement plan = await LatestAsync(client, projectId, query: string.Empty);

        JsonElement csharpOwner = StoryNode(plan, "S1.1").GetProperty("owner");
        csharpOwner.RequiredString("memberName").ShouldBe("Rahul Mehta");
        csharpOwner.GetProperty("storyHours").GetDecimal().ShouldBe(10m);
        StoryNode(plan, "S1.2").GetProperty("owner").RequiredString("memberName").ShouldBe("Lukas Weber");
        StoryNode(plan, "S2.1").GetProperty("owner").RequiredString("memberName").ShouldBe("Lukas Weber");
        JsonElement lukasInEpic = EpicNode(plan, "E1").GetProperty("people").EnumerateArray().Single(person => person.RequiredString("memberName") == "Lukas Weber");
        lukasInEpic.GetProperty("assignedHours").GetDecimal().ShouldBe(16m);
        lukasInEpic.GetProperty("ownedStoryCount").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task A_story_whose_only_task_has_no_qualified_member_is_saved_with_no_owner()
    {
        const string OnlyGo =
            $$"""{"epics":[{"epicKey":"e","title":"E","description":null,"stories":[{"storyKey":"s","title":"S","description":null,"tasks":[{{GoTask}}]}]}]}""";
        using WebApplicationFactory<Program> host = HostWith(new ScriptedPlanningChatClient(OnlyGo));
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithApprovedBlueprintAsync(client, "Hierarchy no owner");

        await WaitUntilStatusAsync(client, projectId, "PlanReady");
        JsonElement plan = await LatestAsync(client, projectId, query: string.Empty);

        StoryNode(plan, "S1.1").GetProperty("owner").ValueKind.ShouldBe(JsonValueKind.Null);
        plan.GetProperty("totals").GetProperty("skillGapTaskCount").GetInt32().ShouldBe(1);
        plan.GetProperty("totals").GetProperty("assignedHours").GetDecimal().ShouldBe(0m);
    }

    [Fact]
    public async Task Filtering_by_skill_gap_status_keeps_the_ancestors_as_context_and_rolls_up_only_the_matching_task()
    {
        using WebApplicationFactory<Program> host = HostWith(new ScriptedPlanningChatClient(ValidTree));
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithApprovedBlueprintAsync(client, "Hierarchy status filter");

        await WaitUntilStatusAsync(client, projectId, "PlanReady");
        JsonElement plan = await LatestAsync(client, projectId, query: "?status=SkillGap");

        plan.GetProperty("epics").EnumerateArray().ShouldHaveSingleItem().RequiredString("epicId").ShouldBe("E1");
        JsonElement epic = EpicNode(plan, "E1");
        epic.GetProperty("isContext").GetBoolean().ShouldBeTrue();
        RollupOf(epic).ShouldBe((1, 20m, 0m, 0m, 20m));
        JsonElement story = epic.GetProperty("stories").EnumerateArray().ShouldHaveSingleItem();
        story.RequiredString("storyId").ShouldBe("S1.1");
        story.GetProperty("taskIds").EnumerateArray().Select(id => id.GetString()).ShouldBe(["T1"]);
        story.GetProperty("owner").RequiredString("memberName").ShouldBe("Rahul Mehta");
        plan.GetProperty("filter").GetProperty("matchedTaskCount").GetInt32().ShouldBe(1);
        plan.GetProperty("totals").GetProperty("taskCount").GetInt32().ShouldBe(4);
        plan.GetProperty("tasks").GetArrayLength().ShouldBe(4);
        plan.GetProperty("charts").GetProperty("hoursByEpic").EnumerateArray().ShouldHaveSingleItem().GetProperty("totalHours").GetDecimal().ShouldBe(20m);
    }

    [Fact]
    public async Task Filtering_by_assignee_shows_only_that_persons_tasks_across_epics_and_the_charts_follow()
    {
        using WebApplicationFactory<Program> host = HostWith(new ScriptedPlanningChatClient(ValidTree));
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithApprovedBlueprintAsync(client, "Hierarchy assignee filter");
        await WaitUntilStatusAsync(client, projectId, "PlanReady");
        JsonElement whole = await LatestAsync(client, projectId, query: string.Empty);
        string lukas = whole.GetProperty("filterOptions").GetProperty("people").EnumerateArray()
            .Single(person => person.RequiredString("memberName") == "Lukas Weber").RequiredString("memberId");

        JsonElement plan = await LatestAsync(client, projectId, query: $"?assignee={lukas}");

        plan.GetProperty("epics").EnumerateArray().Select(epic => epic.RequiredString("epicId")).ShouldBe(["E1", "E2"]);
        EpicNode(plan, "E1").GetProperty("stories").EnumerateArray().ShouldHaveSingleItem().RequiredString("storyId").ShouldBe("S1.2");
        RollupOf(EpicNode(plan, "E1")).ShouldBe((1, 16m, 16m, 0m, 0m));
        plan.GetProperty("filter").GetProperty("matchedTaskCount").GetInt32().ShouldBe(2);
        plan.GetProperty("charts").GetProperty("hoursByEpic").EnumerateArray().Select(row => row.GetProperty("totalHours").GetDecimal()).ShouldBe([16m, 8m]);
        plan.GetProperty("totals").GetProperty("estimatedHours").GetDecimal().ShouldBe(54m);
    }

    [Fact]
    public async Task A_tree_that_stays_invalid_after_the_repair_round_fails_the_run_with_tasks_invalid_and_saves_no_plan_version()
    {
        ScriptedPlanningChatClient model = new(InvalidTree);
        using WebApplicationFactory<Program> host = HostWith(model);
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithApprovedBlueprintAsync(client, "Hierarchy invalid twice");

        JsonElement run = await WaitUntilStatusAsync(client, projectId, "Failed");
        HttpResponseMessage latest = await client.GetAsync(Route($"{ProjectsRoute}/{projectId}/plan-versions/latest"), Cancellation);

        run.GetProperty("failure").RequiredString("code").ShouldBe("TasksInvalid");
        model.DecomposerCalls.ShouldBe(2);
        latest.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync(latest)).RequiredString("code").ShouldBe("Plans.NoPlanYet");
    }

    private WebApplicationFactory<Program> HostWith(ScriptedPlanningChatClient model) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IChatClient>();
            services.AddSingleton<IChatClient>(model);
        }));

    private static string RunsRoute(string projectId) => $"{ProjectsRoute}/{projectId}/planning-runs";

    private static JsonElement.ArrayEnumerator StoriesOf(JsonElement plan, string epicId) => EpicNode(plan, epicId).GetProperty("stories").EnumerateArray();

    private static JsonElement EpicNode(JsonElement plan, string epicId) =>
        plan.GetProperty("epics").EnumerateArray().Single(epic => epic.RequiredString("epicId") == epicId);

    private static JsonElement StoryNode(JsonElement plan, string storyId) =>
        plan.GetProperty("epics").EnumerateArray().SelectMany(epic => epic.GetProperty("stories").EnumerateArray()).Single(story => story.RequiredString("storyId") == storyId);

    private static (int Tasks, decimal Estimated, decimal Assigned, decimal Unassigned, decimal SkillGap) RollupOf(JsonElement node)
    {
        JsonElement rollup = node.GetProperty("rollup");

        return (
            rollup.GetProperty("taskCount").GetInt32(),
            rollup.GetProperty("estimatedHours").GetDecimal(),
            rollup.GetProperty("assignedHours").GetDecimal(),
            rollup.GetProperty("unassignedHours").GetDecimal(),
            rollup.GetProperty("skillGapHours").GetDecimal());
    }

    private static async Task<JsonElement> LatestAsync(HttpClient client, string projectId, string query)
    {
        HttpResponseMessage response = await client.GetAsync(Route($"{ProjectsRoute}/{projectId}/plan-versions/latest{query}"), Cancellation);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return await ReadAsync(response);
    }

    /// <summary>Creates a project from the Go document, starts the run, waits for the blueprint review, approves it and returns.</summary>
    private static async Task<string> ProjectWithApprovedBlueprintAsync(HttpClient client, string name)
    {
        string projectId = await CreateProjectAsync(client, name);
        string documentId = await UploadAcceptedAsync(client, projectId, "spec.md", Document);
        await ReadProgressUntilClosedAsync(client, projectId, documentId);
        HttpResponseMessage started = await client.PostAsync(Route(RunsRoute(projectId)), content: null, Cancellation);
        started.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string runId = (await ReadAsync(started)).RequiredString("runId");
        await WaitUntilStatusAsync(client, projectId, "AwaitingBlueprintReview");
        HttpResponseMessage decided = await client.PostAsJsonAsync(
            Route($"{RunsRoute(projectId)}/{runId}/blueprint-decision"), new { swaps = Array.Empty<object>() }, Cancellation);
        decided.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        return projectId;
    }

    /// <summary>Reads the project's latest run until it has the status, and fails at once when it failed unexpectedly.</summary>
    private static async Task<JsonElement> WaitUntilStatusAsync(HttpClient client, string projectId, string status)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        timeout.CancelAfter(_runTimeout);
        while (true)
        {
            JsonElement run = await ReadAsync(await client.GetAsync(Route($"{RunsRoute(projectId)}/latest"), timeout.Token));
            string current = run.GetProperty("status").GetString() ?? string.Empty;
            if (current == status)
            {
                return run;
            }

            current.ShouldNotBe("Failed", $"Waiting for {status}: {run.GetProperty("failure")}");
            await Task.Delay(TimeSpan.FromMilliseconds(50), timeout.Token);
        }
    }
}
