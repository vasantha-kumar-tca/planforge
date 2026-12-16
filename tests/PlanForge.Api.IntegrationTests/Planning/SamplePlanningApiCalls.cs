using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static PlanForge.Api.IntegrationTests.Projects.ProjectApiCalls;

namespace PlanForge.Api.IntegrationTests.Planning;

/// <summary>Calls shared by the tests that plan a committed sample document with a fake model, from upload to plan version 1.</summary>
internal static class SamplePlanningApiCalls
{
    private static readonly TimeSpan _runTimeout = TimeSpan.FromSeconds(90);

    public static string RunsRoute(string projectId) => $"{ProjectsRoute}/{projectId}/planning-runs";

    public static async Task<string> UploadAcceptedPdfAsync(HttpClient client, string projectId, string file)
    {
        byte[] pdf = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Samples", file), Cancellation);
        HttpResponseMessage response = await UploadAsync(client, projectId, file, pdf);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        return (await ReadAsync(response)).RequiredString("id");
    }

    /// <summary>Uploads the sample, plans it (approving the blueprint unchanged) and returns the project and run IDs once plan version 1 exists.</summary>
    public static async Task<(string ProjectId, string RunId)> PlanAsync(HttpClient client, string file)
    {
        string projectId = await CreateProjectAsync(client, $"Sample {file}");
        string documentId = await UploadAcceptedPdfAsync(client, projectId, file);
        IReadOnlyList<JsonElement> events = await ReadProgressUntilClosedAsync(client, projectId, documentId);
        events[^1].GetProperty("status").GetString().ShouldBe("Ready");
        HttpResponseMessage started = await client.PostAsync(Route(RunsRoute(projectId)), content: null, Cancellation);
        started.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string runId = (await ReadAsync(started)).RequiredString("runId");

        await WaitUntilStatusAsync(client, projectId, "AwaitingBlueprintReview");
        HttpResponseMessage decided = await client.PostAsJsonAsync(
            Route($"{RunsRoute(projectId)}/{runId}/blueprint-decision"), new { swaps = Array.Empty<object>() }, Cancellation);
        decided.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await WaitUntilStatusAsync(client, projectId, "PlanReady");

        return (projectId, runId);
    }

    public static async Task<JsonElement> LatestPlanAsync(HttpClient client, string projectId)
    {
        HttpResponseMessage response = await client.GetAsync(Route($"{ProjectsRoute}/{projectId}/plan-versions/latest"), Cancellation);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return await ReadAsync(response);
    }

    private static async Task WaitUntilStatusAsync(HttpClient client, string projectId, string status)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        timeout.CancelAfter(_runTimeout);
        while (true)
        {
            JsonElement run = await ReadAsync(await client.GetAsync(Route($"{RunsRoute(projectId)}/latest"), timeout.Token));
            string current = run.GetProperty("status").GetString() ?? string.Empty;
            if (current == status)
            {
                return;
            }

            current.ShouldNotBe("Failed", $"Waiting for {status}: {run.GetProperty("failure")}");
            await Task.Delay(TimeSpan.FromMilliseconds(50), timeout.Token);
        }
    }
}
