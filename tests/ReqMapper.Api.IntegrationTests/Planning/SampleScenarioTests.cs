using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static ReqMapper.Api.IntegrationTests.Projects.ProjectApiCalls;

namespace ReqMapper.Api.IntegrationTests.Planning;

/// <summary>
/// The three committed sample documents from the outside (backlog Day 9, B1 to B4): each goes through intake and a whole planning
/// run (real workflow, real quote checks, risk review and allocation; fake model) and ends as plan version 1. The fake model's
/// answers are written by hand per document in <see cref="SampleScenario"/>.
/// </summary>
public sealed class SampleScenarioTests(ReqMapperApiFactory factory) : IClassFixture<ReqMapperApiFactory>
{
    private const string Harbourview = "harbourview-library-requirements.pdf";
    private const string Northmere = "northmere-citizen-portal-requirements.pdf";
    private const string Ledgerline = "ledgerline-payments-requirements.pdf";
    private const string HarbourviewHosting = "All services are hosted in the customer's existing Azure tenant and integrate with their Entra ID.";

    private static readonly TimeSpan _runTimeout = TimeSpan.FromSeconds(90);

    public static TheoryData<string, int> SamplesWithTheirTaskCount => new()
    {
        { Harbourview, 2 },
        { Northmere, 4 },
        { Ledgerline, 3 },
    };

    [Theory]
    [MemberData(nameof(SamplesWithTheirTaskCount))]
    public async Task Each_sample_document_is_ingested_and_planned_to_version_1(string file, int taskCount)
    {
        using WebApplicationFactory<Program> host = HostFor(ScenarioOf(file));
        using HttpClient client = host.CreateClient();

        (string projectId, _) = await PlanAsync(client, file);
        JsonElement plan = await LatestPlanAsync(client, projectId);

        plan.GetProperty("number").GetInt32().ShouldBe(1);
        plan.GetProperty("tasks").GetArrayLength().ShouldBe(taskCount);
    }

    [Fact]
    public async Task The_large_portal_document_reports_steady_progress_and_stays_within_the_chunk_limit()
    {
        using WebApplicationFactory<Program> host = HostFor(SampleScenario.Northmere);
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "Portal progress");
        string documentId = await UploadAcceptedPdfAsync(client, projectId, Northmere);

        IReadOnlyList<JsonElement> events = await ReadProgressUntilClosedAsync(client, projectId, documentId);
        JsonElement rules = await ReadAsync(await client.GetAsync(Route($"{ProjectsRoute}/rules"), Cancellation));

        List<int> percents = [.. events.Where(item => item.GetProperty("percent").ValueKind == JsonValueKind.Number).Select(item => item.GetProperty("percent").GetInt32())];
        percents.Count.ShouldBeGreaterThanOrEqualTo(10);
        percents.ShouldBe([.. percents.Order()]);
        events[^1].GetProperty("status").GetString().ShouldBe("Ready");
        events[^1].GetProperty("chunkCount").GetInt32().ShouldBeLessThan(rules.GetProperty("maxChunksPerDocument").GetInt32());
    }

    [Fact]
    public async Task The_portal_platform_sentence_is_quoted_as_mandated_evidence_on_page_6()
    {
        using WebApplicationFactory<Program> host = HostFor(SampleScenario.Northmere);
        using HttpClient client = host.CreateClient();

        (string projectId, string runId) = await PlanAsync(client, Northmere);
        JsonElement digest = await ReadAsync(await client.GetAsync(Route($"{RunsRoute(projectId)}/{runId}/evidence"), Cancellation));

        JsonElement[] technologies = [.. digest.GetProperty("technologies").EnumerateArray()];
        technologies.Select(item => item.RequiredString("technology")).ShouldBe(SampleScenario.Northmere.Mandates.Select(mandate => mandate.Technology), ignoreOrder: true);
        technologies.ShouldAllBe(item => item.GetProperty("stance").GetString() == "Mandated");
        foreach (JsonElement technology in technologies)
        {
            int evidenceId = technology.GetProperty("evidenceIds").EnumerateArray().First().GetInt32();
            JsonElement evidence = digest.GetProperty("evidence").EnumerateArray().Single(item => item.GetProperty("id").GetInt32() == evidenceId);
            evidence.GetProperty("quote").GetString().ShouldBe(SampleScenario.Northmere.Mandates[0].Sentence);
            evidence.GetProperty("pageNumber").GetInt32().ShouldBe(6);
        }
    }

    [Fact]
    public async Task The_payments_ledger_in_Go_is_unassignable_with_a_hire_recommendation_and_Kafka_rests_on_one_person()
    {
        using WebApplicationFactory<Program> host = HostFor(SampleScenario.Ledgerline);
        using HttpClient client = host.CreateClient();

        (string projectId, _) = await PlanAsync(client, Ledgerline);
        JsonElement plan = await LatestPlanAsync(client, projectId);
        JsonElement risks = plan.GetProperty("risks");

        JsonElement goTask = plan.GetProperty("tasks").EnumerateArray().Single(task => task.RequiredString("skillName") == "Go");
        goTask.GetProperty("status").GetString().ShouldBe("SkillGap");
        JsonElement unassignable = risks.GetProperty("unassignable").EnumerateArray().ShouldHaveSingleItem();
        unassignable.RequiredString("taskId").ShouldBe(goTask.RequiredString("taskId"));
        unassignable.GetProperty("recommendation").GetString().ShouldBe("Hire");
        JsonElement busFactor = risks.GetProperty("busFactor").EnumerateArray().Single(item => item.RequiredString("skillName") == "Kafka");
        busFactor.RequiredString("memberName").ShouldBe("Daniel Okafor");
    }

    [Fact]
    public async Task No_trace_span_carries_document_text_or_prompt_content()
    {
        ConcurrentBag<string> values = [];
        int spans = 0;
        using ActivityListener listener = new()
        {
            ShouldListenTo = source => source.Name.StartsWith("ReqMapper.", StringComparison.Ordinal),
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                Interlocked.Increment(ref spans);
                values.Add(activity.DisplayName);
                foreach (KeyValuePair<string, object?> tag in activity.TagObjects)
                {
                    values.Add(tag.Value?.ToString() ?? string.Empty);
                }

                foreach (ActivityEvent traceEvent in activity.Events)
                {
                    values.Add(traceEvent.Name);
                    foreach (KeyValuePair<string, object?> tag in traceEvent.Tags)
                    {
                        values.Add(tag.Value?.ToString() ?? string.Empty);
                    }
                }
            },
        };
        ActivitySource.AddActivityListener(listener);
        using WebApplicationFactory<Program> host = HostFor(SampleScenario.Harbourview);
        using HttpClient client = host.CreateClient();

        await PlanAsync(client, Harbourview);

        spans.ShouldBeGreaterThan(0);
        string[] forbidden = [HarbourviewHosting, "<requirements_digest>", "<approved_blueprint>", "<findings>", "Entra ID"];
        foreach (string value in values)
        {
            forbidden.ShouldAllBe(text => !value.Contains(text, StringComparison.Ordinal), value);
        }
    }

    private static SampleScenario ScenarioOf(string file) => file switch
    {
        Harbourview => SampleScenario.Harbourview,
        Northmere => SampleScenario.Northmere,
        Ledgerline => SampleScenario.Ledgerline,
        _ => throw new ArgumentOutOfRangeException(nameof(file), file, "Not a sample document."),
    };

    private WebApplicationFactory<Program> HostFor(SampleScenario scenario) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IChatClient>();
            services.AddSingleton<IChatClient>(new SampleScenarioChatClient(scenario));
        }));

    private static string RunsRoute(string projectId) => $"{ProjectsRoute}/{projectId}/planning-runs";

    private static async Task<string> UploadAcceptedPdfAsync(HttpClient client, string projectId, string file)
    {
        byte[] pdf = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Samples", file), Cancellation);
        HttpResponseMessage response = await UploadAsync(client, projectId, file, pdf);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        return (await ReadAsync(response)).RequiredString("id");
    }

    /// <summary>Uploads the sample, plans it (approving the blueprint unchanged) and returns the project and run IDs once plan version 1 exists.</summary>
    private static async Task<(string ProjectId, string RunId)> PlanAsync(HttpClient client, string file)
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

    private static async Task<JsonElement> LatestPlanAsync(HttpClient client, string projectId)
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
