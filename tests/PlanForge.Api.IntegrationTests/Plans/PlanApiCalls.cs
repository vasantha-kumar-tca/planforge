using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Api.IntegrationTests.Planning;
using static PlanForge.Api.IntegrationTests.Projects.ProjectApiCalls;

namespace PlanForge.Api.IntegrationTests.Plans;

/// <summary>Calls shared by the plan version tests: a host with the gated workflow, and a project planned up to version 1.</summary>
internal static class PlanApiCalls
{
    private static readonly TimeSpan _runTimeout = TimeSpan.FromSeconds(30);

    public static string VersionsRoute(string projectId) => $"{ProjectsRoute}/{projectId}/plan-versions";

    /// <summary>The API with the planning workflow replaced; <paramref name="configure"/> may replace more services.</summary>
    public static WebApplicationFactory<Program> HostWith(
        this PlanForgeApiFactory factory, GatedPlanningWorkflow workflow, Action<IServiceCollection>? configure = null) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPlanningWorkflow>();
            services.AddSingleton<IPlanningWorkflow>(workflow);
            configure?.Invoke(services);
        }));

    public static async Task<JsonElement> LatestAsync(HttpClient client, string projectId)
    {
        HttpResponseMessage response = await client.GetAsync(Route($"{VersionsRoute(projectId)}/latest"), Cancellation);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await ReadAsync(response);
    }

    /// <summary>Creates a project, runs the planning to the review, approves the blueprint and waits for plan version 1.</summary>
    public static async Task<string> PlannedProjectAsync(HttpClient client, WebApplicationFactory<Program> host, string name)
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

    public static async Task WaitUntilStatusAsync(HttpClient client, string runRoute, string status)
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
