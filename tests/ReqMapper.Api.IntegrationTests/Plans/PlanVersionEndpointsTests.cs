using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Api.IntegrationTests.Planning;
using static ReqMapper.Api.IntegrationTests.Projects.ProjectApiCalls;

namespace ReqMapper.Api.IntegrationTests.Plans;

public sealed class PlanVersionEndpointsTests(ReqMapperApiFactory factory) : IClassFixture<ReqMapperApiFactory>
{
    private static readonly TimeSpan _runTimeout = TimeSpan.FromSeconds(30);

    private static string VersionsRoute(string projectId) => $"{ProjectsRoute}/{projectId}/plan-versions";

    [Fact]
    public async Task The_latest_version_of_a_planned_project_is_version_one_with_its_tasks_and_totals()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Latest plan");

        HttpResponseMessage response = await client.GetAsync(Route($"{VersionsRoute(projectId)}/latest"), Cancellation);
        JsonElement plan = await ReadAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        plan.GetProperty("number").GetInt32().ShouldBe(1);
        plan.GetProperty("basedOnVersionId").ValueKind.ShouldBe(JsonValueKind.Null);
        plan.GetProperty("estimateChange").ValueKind.ShouldBe(JsonValueKind.Null);
        JsonElement task = plan.GetProperty("tasks").EnumerateArray().ShouldHaveSingleItem();
        task.GetProperty("taskId").GetString().ShouldBe("T1");
        task.GetProperty("estimatedHours").GetDecimal().ShouldBe(20m);
        task.GetProperty("status").GetString().ShouldBe("SkillGap");
        task.GetProperty("storyId").GetString().ShouldBe("S1.1");
        JsonElement totals = plan.GetProperty("totals");
        totals.GetProperty("unassignedTaskCount").GetInt32().ShouldBe(0);
        totals.GetProperty("skillGapTaskCount").GetInt32().ShouldBe(1);
        totals.GetProperty("skillGapHours").GetDecimal().ShouldBe(20m);
        JsonElement epic = plan.GetProperty("epics").EnumerateArray().ShouldHaveSingleItem();
        epic.GetProperty("epicId").GetString().ShouldBe("E1");
        epic.GetProperty("rollup").GetProperty("skillGapHours").GetDecimal().ShouldBe(20m);
        epic.GetProperty("stories").EnumerateArray().ShouldHaveSingleItem().GetProperty("owner").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task A_version_is_read_by_its_id()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Version by id");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage response = await client.GetAsync(Route($"{VersionsRoute(projectId)}/{versionId}"), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync(response)).RequiredString("versionId").ShouldBe(versionId);
    }

    [Fact]
    public async Task A_project_without_a_plan_returns_404_no_plan_yet()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "No plan");

        HttpResponseMessage response = await client.GetAsync(Route($"{VersionsRoute(projectId)}/latest"), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync(response)).RequiredString("code").ShouldBe("Plans.NoPlanYet");
    }

    [Fact]
    public async Task An_unknown_version_returns_404_version_not_found()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "Unknown version");

        HttpResponseMessage response = await client.GetAsync(Route($"{VersionsRoute(projectId)}/{Guid.NewGuid()}"), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync(response)).RequiredString("code").ShouldBe("Plans.VersionNotFound");
    }

    [Fact]
    public async Task Changing_an_estimate_returns_201_with_a_new_version_that_the_location_reads()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Change an estimate");
        JsonElement first = await LatestAsync(client, projectId);

        HttpResponseMessage response = await ChangeAsync(client, projectId, first.RequiredString("versionId"), "T1", 30.5m);
        JsonElement second = await ReadAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.GetProperty("number").GetInt32().ShouldBe(2);
        second.GetProperty("basedOnVersionNumber").GetInt32().ShouldBe(1);
        second.GetProperty("basedOnVersionId").GetString().ShouldBe(first.RequiredString("versionId"));
        JsonElement change = second.GetProperty("estimateChange");
        change.GetProperty("taskId").GetString().ShouldBe("T1");
        change.GetProperty("fromHours").GetDecimal().ShouldBe(20m);
        change.GetProperty("toHours").GetDecimal().ShouldBe(30.5m);
        string location = response.Headers.Location.ShouldNotBeNull().ToString();
        location.ShouldEndWith($"{VersionsRoute(projectId)}/{second.RequiredString("versionId")}");
        (await LatestAsync(client, projectId)).GetProperty("number").GetInt32().ShouldBe(2);
    }

    [Fact]
    public async Task Changing_the_estimate_of_a_task_the_plan_does_not_have_returns_400_unknown_task()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Unknown task");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage response = await ChangeAsync(client, projectId, versionId, "T99", 5m);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).RequiredString("code").ShouldBe("Plans.UnknownTask");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(400.5)]
    [InlineData(10.123)]
    public async Task Hours_outside_the_allowed_range_return_400_with_an_error_on_estimated_hours(double hours)
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, $"Bad hours {hours}");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage response = await ChangeAsync(client, projectId, versionId, "T1", (decimal)hours);
        JsonElement problem = await ReadAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem.GetProperty("errors").GetProperty("estimatedHours").GetArrayLength().ShouldBeGreaterThan(0);
        problem.TryGetProperty("code", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task A_body_without_estimated_hours_returns_400_with_an_error_on_estimated_hours()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Missing hours");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route($"{VersionsRoute(projectId)}/{versionId}/estimate-changes"), new { taskId = "T1" }, Cancellation);
        JsonElement problem = await ReadAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem.GetProperty("errors").GetProperty("estimatedHours").GetArrayLength().ShouldBeGreaterThan(0);
        problem.TryGetProperty("code", out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task A_missing_or_blank_task_id_returns_400_with_an_error_on_task_id(string? taskId)
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, $"Bad task id {taskId?.Length}");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route($"{VersionsRoute(projectId)}/{versionId}/estimate-changes"), new { taskId, estimatedHours = 5m }, Cancellation);
        JsonElement problem = await ReadAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem.GetProperty("errors").GetProperty("taskId").GetArrayLength().ShouldBeGreaterThan(0);
        problem.TryGetProperty("code", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task Changing_an_estimate_of_a_version_that_is_not_the_latest_returns_409_version_stale()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Stale version");
        string firstId = (await LatestAsync(client, projectId)).RequiredString("versionId");
        (await ChangeAsync(client, projectId, firstId, "T1", 25m)).StatusCode.ShouldBe(HttpStatusCode.Created);

        HttpResponseMessage response = await ChangeAsync(client, projectId, firstId, "T1", 26m);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(response)).RequiredString("code").ShouldBe("Plans.VersionStale");
    }

    [Fact]
    public async Task Changing_an_estimate_of_an_unknown_version_returns_404_version_not_found()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "Estimate on nothing");

        HttpResponseMessage response = await ChangeAsync(client, projectId, Guid.NewGuid().ToString(), "T1", 5m);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync(response)).RequiredString("code").ShouldBe("Plans.VersionNotFound");
    }

    [Fact]
    public async Task Changing_an_estimate_of_a_deleted_project_returns_404_project_not_found()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Deleted project");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");
        (await client.DeleteAsync(Route($"{ProjectsRoute}/{projectId}"), Cancellation)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        HttpResponseMessage response = await ChangeAsync(client, projectId, versionId, "T1", 5m);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync(response)).RequiredString("code").ShouldBe("Projects.ProjectNotFound");
    }

    [Fact]
    public async Task Without_a_filter_the_response_echoes_an_empty_filter_with_the_options_and_charts()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Unfiltered plan");

        JsonElement plan = await LatestAsync(client, projectId);

        JsonElement filter = plan.GetProperty("filter");
        filter.GetProperty("matchedTaskCount").GetInt32().ShouldBe(1);
        filter.GetProperty("q").ValueKind.ShouldBe(JsonValueKind.Null);
        filter.GetProperty("assignee").ValueKind.ShouldBe(JsonValueKind.Null);
        filter.GetProperty("layer").ValueKind.ShouldBe(JsonValueKind.Null);
        filter.GetProperty("status").ValueKind.ShouldBe(JsonValueKind.Null);
        JsonElement options = plan.GetProperty("filterOptions");
        options.GetProperty("people").GetArrayLength().ShouldBe(0);
        options.GetProperty("layers").EnumerateArray().Select(layer => layer.GetString()).ShouldBe(["Backend"]);
        JsonElement charts = plan.GetProperty("charts");
        charts.GetProperty("hoursByEpic").EnumerateArray().ShouldHaveSingleItem().GetProperty("totalHours").GetDecimal().ShouldBe(20m);
        charts.GetProperty("hoursByLayer").GetArrayLength().ShouldBe(1);
        charts.GetProperty("hoursBySkill").GetArrayLength().ShouldBe(1);
        charts.TryGetProperty("peopleLoad", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Filter_query_values_are_bound_on_the_latest_and_the_by_id_routes_and_echoed_normalised()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Filtered reads");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");
        string query = "?q=%20invoices%20&layer=backend&status=skillGap";

        foreach (string route in new[] { $"{VersionsRoute(projectId)}/latest{query}", $"{VersionsRoute(projectId)}/{versionId}{query}" })
        {
            HttpResponseMessage response = await client.GetAsync(Route(route), Cancellation);
            JsonElement plan = await ReadAsync(response);

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            JsonElement filter = plan.GetProperty("filter");
            filter.GetProperty("q").GetString().ShouldBe("invoices");
            filter.GetProperty("layer").GetString().ShouldBe("backend");
            filter.GetProperty("status").GetString().ShouldBe("SkillGap");
            filter.GetProperty("matchedTaskCount").GetInt32().ShouldBe(1);
            plan.GetProperty("totals").GetProperty("taskCount").GetInt32().ShouldBe(1);
        }
    }

    [Fact]
    public async Task A_filter_that_matches_nothing_returns_200_with_no_epics_and_whole_plan_totals()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Empty filter result");

        HttpResponseMessage response = await client.GetAsync(
            Route($"{VersionsRoute(projectId)}/latest?assignee={Guid.NewGuid()}&layer=Nowhere"), Cancellation);
        JsonElement plan = await ReadAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        plan.GetProperty("epics").GetArrayLength().ShouldBe(0);
        plan.GetProperty("filter").GetProperty("matchedTaskCount").GetInt32().ShouldBe(0);
        plan.GetProperty("charts").GetProperty("hoursByEpic").GetArrayLength().ShouldBe(0);
        plan.GetProperty("totals").GetProperty("taskCount").GetInt32().ShouldBe(1);
        plan.GetProperty("tasks").GetArrayLength().ShouldBe(1);
    }

    [Theory]
    [InlineData("latest")]
    [InlineData("by-id")]
    public async Task An_unknown_status_returns_400_with_an_error_on_status(string route)
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, $"Bad status {route}");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");
        string segment = route == "latest" ? "latest" : versionId;

        HttpResponseMessage response = await client.GetAsync(Route($"{VersionsRoute(projectId)}/{segment}?status=Done"), Cancellation);
        JsonElement problem = await ReadAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem.GetProperty("errors").GetProperty("status").GetArrayLength().ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Search_text_over_100_characters_returns_400_with_an_error_on_q()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Long search");

        HttpResponseMessage tooLong = await client.GetAsync(Route($"{VersionsRoute(projectId)}/latest?q={new string('a', 101)}"), Cancellation);
        HttpResponseMessage longest = await client.GetAsync(Route($"{VersionsRoute(projectId)}/latest?q={new string('a', 100)}"), Cancellation);

        tooLong.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(tooLong)).GetProperty("errors").GetProperty("q").GetArrayLength().ShouldBeGreaterThan(0);
        longest.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Several_invalid_filter_values_return_one_400_listing_every_field()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Two bad filters");

        HttpResponseMessage response = await client.GetAsync(Route($"{VersionsRoute(projectId)}/latest?q={new string('a', 101)}&status=Done"), Cancellation);
        JsonElement errors = (await ReadAsync(response)).GetProperty("errors");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        errors.GetProperty("q").GetArrayLength().ShouldBeGreaterThan(0);
        errors.GetProperty("status").GetArrayLength().ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task A_malformed_assignee_returns_400()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Bad assignee");

        HttpResponseMessage response = await client.GetAsync(Route($"{VersionsRoute(projectId)}/latest?assignee=not-a-guid"), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Changing_an_estimate_with_a_filter_returns_201_with_the_filtered_new_version()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Filtered estimate change");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route($"{VersionsRoute(projectId)}/{versionId}/estimate-changes?status=skillgap&q=invoices"),
            new { taskId = "T1", estimatedHours = 30m },
            Cancellation);
        JsonElement second = await ReadAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.GetProperty("number").GetInt32().ShouldBe(2);
        JsonElement filter = second.GetProperty("filter");
        filter.GetProperty("status").GetString().ShouldBe("SkillGap");
        filter.GetProperty("q").GetString().ShouldBe("invoices");
        filter.GetProperty("matchedTaskCount").GetInt32().ShouldBe(1);
        second.GetProperty("epics").EnumerateArray().ShouldHaveSingleItem().GetProperty("rollup").GetProperty("estimatedHours").GetDecimal().ShouldBe(30m);
    }

    [Fact]
    public async Task Changing_an_estimate_with_an_unknown_status_returns_400_and_makes_no_version()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Bad status on edit");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route($"{VersionsRoute(projectId)}/{versionId}/estimate-changes?status=Done"),
            new { taskId = "T1", estimatedHours = 30m },
            Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("errors").GetProperty("status").GetArrayLength().ShouldBeGreaterThan(0);
        (await LatestAsync(client, projectId)).GetProperty("number").GetInt32().ShouldBe(1);
    }

    private WebApplicationFactory<Program> HostWith(GatedPlanningWorkflow workflow) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPlanningWorkflow>();
            services.AddSingleton<IPlanningWorkflow>(workflow);
        }));

    private static Task<HttpResponseMessage> ChangeAsync(HttpClient client, string projectId, string versionId, string taskId, decimal hours) =>
        client.PostAsJsonAsync(Route($"{VersionsRoute(projectId)}/{versionId}/estimate-changes"), new { taskId, estimatedHours = hours }, Cancellation);

    private static async Task<JsonElement> LatestAsync(HttpClient client, string projectId)
    {
        HttpResponseMessage response = await client.GetAsync(Route($"{VersionsRoute(projectId)}/latest"), Cancellation);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await ReadAsync(response);
    }

    /// <summary>Creates a project, runs the planning to the review, approves the blueprint and waits for plan version 1.</summary>
    private static async Task<string> PlannedProjectAsync(HttpClient client, WebApplicationFactory<Program> host, string name)
    {
        GatedPlanningWorkflow workflow = (GatedPlanningWorkflow)host.Services.GetRequiredService<IPlanningWorkflow>();
        string projectId = await CreateProjectAsync(client, name);
        string documentId = await UploadAcceptedAsync(client, projectId, "spec.md", "# Data\n\nUse PostgreSQL.\n");
        await ReadProgressUntilClosedAsync(client, projectId, documentId);
        string runsRoute = $"{ProjectsRoute}/{projectId}/planning-runs";
        HttpResponseMessage started = await client.PostAsync(Route(runsRoute), content: null, Cancellation);
        started.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string runId = (await ReadAsync(started)).RequiredString("runId");
        workflow.Release();
        await WaitUntilStatusAsync(client, $"{runsRoute}/{runId}", "AwaitingBlueprintReview");
        HttpResponseMessage decided = await client.PostAsJsonAsync(
            Route($"{runsRoute}/{runId}/blueprint-decision"), new { swaps = Array.Empty<object>() }, Cancellation);
        decided.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await WaitUntilStatusAsync(client, $"{runsRoute}/{runId}", "PlanReady");
        return projectId;
    }

    private static async Task WaitUntilStatusAsync(HttpClient client, string runRoute, string status)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        timeout.CancelAfter(_runTimeout);
        while (true)
        {
            JsonElement run = await ReadAsync(await client.GetAsync(Route(runRoute), timeout.Token));
            if (run.GetProperty("status").GetString() == status)
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50), timeout.Token);
        }
    }
}
