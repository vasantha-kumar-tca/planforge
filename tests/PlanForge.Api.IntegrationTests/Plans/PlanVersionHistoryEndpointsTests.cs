using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PlanForge.Agents.Abstractions.Allocation;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Api.IntegrationTests.Planning;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.Projects;
using PlanForge.Infrastructure.Persistence;
using static PlanForge.Api.IntegrationTests.Plans.PlanApiCalls;
using static PlanForge.Api.IntegrationTests.Projects.ProjectApiCalls;

namespace PlanForge.Api.IntegrationTests.Plans;

/// <summary>The version list, the comparison and the restore routes (Day 7a).</summary>
public sealed class PlanVersionHistoryEndpointsTests(PlanForgeApiFactory factory) : IClassFixture<PlanForgeApiFactory>
{
    private static readonly DateTimeOffset _savedAt = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private WebApplicationFactory<Program> HostWith(GatedPlanningWorkflow workflow) => factory.HostWith(workflow);

    private static Task<HttpResponseMessage> EditAsync(HttpClient client, string projectId, string versionId, decimal hours) =>
        client.PostAsJsonAsync(
            Route($"{VersionsRoute(projectId)}/{versionId}/estimate-changes"), new { taskId = "T1", estimatedHours = hours }, Cancellation);

    private static Task<HttpResponseMessage> RestoreAsync(HttpClient client, string projectId, string versionId, string? currentVersionId) =>
        client.PostAsJsonAsync(Route($"{VersionsRoute(projectId)}/{versionId}/restore"), new { currentVersionId }, Cancellation);

    private static Task<HttpResponseMessage> CompareAsync(HttpClient client, string projectId, string from, string to) =>
        client.GetAsync(Route($"{VersionsRoute(projectId)}/compare?from={from}&to={to}"), Cancellation);

    /// <summary>Plans a project and edits its estimate twice; returns the ids of versions 1, 2 and 3.</summary>
    private static async Task<(string ProjectId, string First, string Second, string Third)> ThreeVersionsAsync(
        HttpClient client, WebApplicationFactory<Program> host, string name)
    {
        string projectId = await PlannedProjectAsync(client, host, name);
        string first = (await LatestAsync(client, projectId)).RequiredString("versionId");
        string second = (await ReadAsync(await EditAsync(client, projectId, first, 25m))).RequiredString("versionId");
        string third = (await ReadAsync(await EditAsync(client, projectId, second, 30m))).RequiredString("versionId");
        return (projectId, first, second, third);
    }

    private async Task<string> SeedProjectOfAnotherOwnerAsync()
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PlanForgeDbContext>();
        var project = Project.Create(new UserId(Guid.NewGuid()), ProjectDetails.Create("Another owner plan", 10).Value, _savedAt);
        database.Projects.Add(project);
        await database.SaveChangesAsync(Cancellation);
        return project.Id.Value.ToString();
    }

    [Fact]
    public async Task The_list_has_every_version_newest_first_with_origin_and_only_the_latest_current()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        (string projectId, string first, _, string third) = await ThreeVersionsAsync(client, host, "List versions");

        HttpResponseMessage response = await client.GetAsync(Route(VersionsRoute(projectId)), Cancellation);
        JsonElement[] versions = [.. (await ReadAsync(response)).GetProperty("versions").EnumerateArray()];

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        versions.Select(version => version.GetProperty("number").GetInt32()).ShouldBe([3, 2, 1]);
        versions.Select(version => version.GetProperty("isCurrent").GetBoolean()).ShouldBe([true, false, false]);
        versions.Select(version => version.RequiredString("origin")).ShouldBe(["EstimateEdit", "EstimateEdit", "PlanningRun"]);
        versions[0].RequiredString("versionId").ShouldBe(third);
        versions[2].RequiredString("versionId").ShouldBe(first);
    }

    [Fact]
    public async Task A_project_without_a_plan_has_an_empty_list()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "No versions");

        HttpResponseMessage response = await client.GetAsync(Route(VersionsRoute(projectId)), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync(response)).GetProperty("versions").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task Comparing_two_versions_lists_the_task_that_changed()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        (string projectId, string first, _, string third) = await ThreeVersionsAsync(client, host, "Compare versions");

        HttpResponseMessage response = await CompareAsync(client, projectId, first, third);
        JsonElement comparison = await ReadAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        comparison.GetProperty("fromNumber").GetInt32().ShouldBe(1);
        comparison.GetProperty("toNumber").GetInt32().ShouldBe(3);
        JsonElement task = comparison.GetProperty("tasks").EnumerateArray().ShouldHaveSingleItem();
        task.GetProperty("taskId").GetString().ShouldBe("T1");
        task.GetProperty("fromEstimatedHours").GetDecimal().ShouldBe(20m);
        task.GetProperty("toEstimatedHours").GetDecimal().ShouldBe(30m);
    }

    [Fact]
    public async Task Comparing_a_version_with_itself_returns_400_compare_same_version()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Compare same");
        string first = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage response = await CompareAsync(client, projectId, first, first);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).RequiredString("code").ShouldBe("Plans.CompareSameVersion");
    }

    [Fact]
    public async Task Comparing_without_a_version_returns_400_with_an_error_on_that_parameter()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Compare missing");
        string first = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage noTo = await client.GetAsync(Route($"{VersionsRoute(projectId)}/compare?from={first}"), Cancellation);
        HttpResponseMessage noFrom = await client.GetAsync(Route($"{VersionsRoute(projectId)}/compare?to={first}"), Cancellation);

        noTo.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(noTo)).GetProperty("errors").GetProperty("toVersionId").GetArrayLength().ShouldBeGreaterThan(0);
        noFrom.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(noFrom)).GetProperty("errors").GetProperty("fromVersionId").GetArrayLength().ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Restoring_version_one_while_three_is_current_returns_201_with_version_four()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        (string projectId, string first, string second, string third) = await ThreeVersionsAsync(client, host, "Restore v1");

        HttpResponseMessage response = await RestoreAsync(client, projectId, first, third);
        JsonElement restored = await ReadAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        restored.GetProperty("number").GetInt32().ShouldBe(4);
        restored.RequiredString("origin").ShouldBe("Restore");
        restored.GetProperty("restoredFromVersionNumber").GetInt32().ShouldBe(1);
        restored.GetProperty("isCurrent").GetBoolean().ShouldBeTrue();
        restored.GetProperty("tasks").EnumerateArray().ShouldHaveSingleItem().GetProperty("estimatedHours").GetDecimal().ShouldBe(20m);
        response.Headers.Location.ShouldNotBeNull().ToString().ShouldEndWith($"{VersionsRoute(projectId)}/{restored.RequiredString("versionId")}");
        HttpResponseMessage list = await client.GetAsync(Route(VersionsRoute(projectId)), Cancellation);
        JsonElement[] versions = [.. (await ReadAsync(list)).GetProperty("versions").EnumerateArray()];
        versions.Select(version => version.GetProperty("number").GetInt32()).ShouldBe([4, 3, 2, 1]);
        versions.Select(version => version.RequiredString("versionId")).ShouldContain(second);
        (await ReadAsync(await client.GetAsync(Route($"{VersionsRoute(projectId)}/{third}"), Cancellation)))
            .GetProperty("isCurrent").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task Restoring_the_current_version_returns_400_restore_current_version()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Restore current");
        string first = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage response = await RestoreAsync(client, projectId, first, first);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).RequiredString("code").ShouldBe("Plans.RestoreCurrentVersion");
    }

    [Fact]
    public async Task Restoring_from_a_screen_that_is_not_on_the_latest_version_returns_409_version_stale()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        (string projectId, string first, string second, _) = await ThreeVersionsAsync(client, host, "Restore stale");

        HttpResponseMessage response = await RestoreAsync(client, projectId, first, second);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(response)).RequiredString("code").ShouldBe("Plans.VersionStale");
    }

    [Fact]
    public async Task Restoring_without_the_current_version_returns_400_with_an_error_on_it()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Restore no current");
        string first = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage response = await RestoreAsync(client, projectId, first, null);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("errors").GetProperty("currentVersionId").GetArrayLength().ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Editing_an_older_version_returns_409_version_stale()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        (string projectId, string first, _, _) = await ThreeVersionsAsync(client, host, "Edit older");

        HttpResponseMessage response = await EditAsync(client, projectId, first, 35m);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(response)).RequiredString("code").ShouldBe("Plans.VersionStale");
    }

    [Fact]
    public async Task Pinning_a_task_on_an_older_version_returns_409_version_stale()
    {
        Guid memberId = Guid.NewGuid();
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow(GatedPlanningWorkflow.ProposalWith(memberId)));
        using HttpClient client = host.CreateClient();
        (string projectId, string first, _, _) = await ThreeVersionsAsync(client, host, "Pin older");

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route($"{VersionsRoute(projectId)}/{first}/pin-changes"), new { taskId = "T1", memberId }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(response)).RequiredString("code").ShouldBe("Plans.VersionStale");
    }

    [Fact]
    public async Task Applying_a_suggestion_on_an_older_version_returns_409_version_stale()
    {
        Guid memberId = Guid.NewGuid();
        IAllocationReviewer reviewer = ReviewerReturning(SuggestingReview(memberId));
        using WebApplicationFactory<Program> host = factory.HostWith(
            new GatedPlanningWorkflow(GatedPlanningWorkflow.ProposalWith(memberId)),
            services =>
            {
                services.RemoveAll<IAllocationReviewer>();
                services.AddSingleton(reviewer);
            });
        using HttpClient client = host.CreateClient();
        (string projectId, string first, _, _) = await ThreeVersionsAsync(client, host, "Apply older");
        (await client.PostAsync(Route($"{VersionsRoute(projectId)}/{first}/commentary"), content: null, Cancellation))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        HttpResponseMessage response = await client.PostAsync(
            Route($"{VersionsRoute(projectId)}/{first}/suggestions/SG1/apply"), content: null, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(response)).RequiredString("code").ShouldBe("Plans.VersionStale");
    }

    private static IAllocationReviewer ReviewerReturning(AllocationReviewResult result)
    {
        IAllocationReviewer reviewer = Substitute.For<IAllocationReviewer>();
        reviewer.ReviewAsync(default!, default, default).ReturnsForAnyArgs(result);
        return reviewer;
    }

    private static AllocationReviewResult SuggestingReview(Guid memberId)
    {
        var member = new MemberId(memberId);
        var change = new SuggestedChange([new TaskPin("T1", member)], "Keeps the invoices with one person.");
        var accepted = new AcceptedSuggestion(
            "SG1", change, [new MemberHoursChange(member, 20m, 24m)], [], [new MovedTask("T1", member)]);
        var review = new AllocationReview([new AllocationExplanation("T1", member, "Only person with C#.")], [accepted], []);
        return new AllocationReviewResult(AllocationReviewOutcome.Completed, review);
    }

    [Fact]
    public async Task Another_owners_project_returns_404_on_all_three_routes()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await SeedProjectOfAnotherOwnerAsync();
        string anyId = Guid.NewGuid().ToString();

        HttpResponseMessage list = await client.GetAsync(Route(VersionsRoute(projectId)), Cancellation);
        HttpResponseMessage compare = await CompareAsync(client, projectId, anyId, Guid.NewGuid().ToString());
        HttpResponseMessage restore = await RestoreAsync(client, projectId, anyId, Guid.NewGuid().ToString());

        list.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        compare.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        restore.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_version_of_another_project_returns_404_on_compare_and_restore()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Own plan");
        string otherProjectId = await PlannedProjectAsync(client, host, "Other plan");
        string own = (await LatestAsync(client, projectId)).RequiredString("versionId");
        string foreign = (await LatestAsync(client, otherProjectId)).RequiredString("versionId");

        HttpResponseMessage compare = await CompareAsync(client, projectId, own, foreign);
        HttpResponseMessage restore = await RestoreAsync(client, projectId, foreign, own);

        compare.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync(compare)).RequiredString("code").ShouldBe("Plans.VersionNotFound");
        restore.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
