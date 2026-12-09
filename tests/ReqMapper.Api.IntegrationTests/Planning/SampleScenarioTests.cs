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
using ReqMapper.Agents.Abstractions.Presentation;
using ReqMapper.Infrastructure.Agents.Presentation;
using ReqMapper.Testing.Documents;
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

    private const string DeckContentType = "application/vnd.openxmlformats-officedocument.presentationml.presentation";
    private const string DeckNarrativeHeader = "ReqMapper-Deck-Narrative";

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

    [Fact]
    public async Task The_executive_deck_of_a_sample_is_a_short_valid_file_with_the_agent_summary_and_the_plan_titles()
    {
        using WebApplicationFactory<Program> host = HostFor(SampleScenario.Harbourview);
        using HttpClient client = host.CreateClient();
        (string projectId, _) = await PlanAsync(client, Harbourview);

        using HttpResponseMessage response = await GetDeckAsync(client, projectId, "executive");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe(DeckContentType);
        response.Content.Headers.ContentDisposition?.DispositionType.ShouldBe("attachment");
        response.Content.Headers.ContentDisposition?.FileName.ShouldBe("sample-harbourview-library-requirements-pdf-v1-executive.pptx");
        response.Content.Headers.ContentDisposition?.FileNameStar.ShouldBe("sample-harbourview-library-requirements-pdf-v1-executive.pptx");
        response.Headers.GetValues(DeckNarrativeHeader).ShouldBe(["Agent"]);
        response.Headers.GetValues("Access-Control-Expose-Headers").Single().ShouldContain(DeckNarrativeHeader);
        IReadOnlyList<DeckSlideText> slides = DeckReader.Read(await response.Content.ReadAsByteArrayAsync(Cancellation));
        slides.Count.ShouldBeInRange(3, 12);
        slides[0].AllText.ShouldContain("Sample harbourview-library-requirements.pdf");
        slides.Select(slide => slide.Title).ShouldContain("Executive summary");
        slides.Select(slide => slide.Title).ShouldContain("Timeline and effort");
        slides.ShouldContain(slide => slide.AllText.Contains("The plan covers the documented scope", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_technical_deck_has_more_slides_than_the_executive_deck_of_the_same_plan()
    {
        using WebApplicationFactory<Program> host = HostFor(SampleScenario.Harbourview);
        using HttpClient client = host.CreateClient();
        (string projectId, _) = await PlanAsync(client, Harbourview);

        IReadOnlyList<DeckSlideText> executive = await ReadDeckAsync(client, projectId, "executive");
        IReadOnlyList<DeckSlideText> technical = await ReadDeckAsync(client, projectId, "technical");

        executive.Count.ShouldBeInRange(3, 12);
        technical.Count.ShouldBeInRange(3, 40);
        technical.Count.ShouldBeGreaterThan(executive.Count);
        technical.Select(slide => slide.Title).ShouldContain("Epic and task breakdown");
        technical.ShouldContain(slide => slide.AllText.Contains("Host the services in the customer", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_large_portal_plan_makes_a_longer_technical_deck_than_the_small_library_plan()
    {
        using WebApplicationFactory<Program> host = HostFor(SampleScenario.Northmere);
        using HttpClient client = host.CreateClient();
        (string northmereId, _) = await PlanAsync(client, Northmere);
        using WebApplicationFactory<Program> library = HostFor(SampleScenario.Harbourview);
        using HttpClient libraryClient = library.CreateClient();
        (string harbourviewId, _) = await PlanAsync(libraryClient, Harbourview);

        IReadOnlyList<DeckSlideText> portal = await ReadDeckAsync(client, northmereId, "technical");
        IReadOnlyList<DeckSlideText> small = await ReadDeckAsync(libraryClient, harbourviewId, "technical");

        portal.Count.ShouldBeInRange(3, 40);
        small.Count.ShouldBeInRange(3, 40);
        portal.Count.ShouldBeGreaterThan(small.Count);
    }

    [Fact]
    public async Task The_Go_skill_gap_of_the_payments_plan_is_on_the_gap_slide_with_its_hire_recommendation()
    {
        using WebApplicationFactory<Program> host = HostFor(SampleScenario.Ledgerline);
        using HttpClient client = host.CreateClient();
        (string projectId, _) = await PlanAsync(client, Ledgerline);

        IReadOnlyList<DeckSlideText> slides = await ReadDeckAsync(client, projectId, "executive");

        slides.Count.ShouldBeInRange(3, 12);
        DeckSlideText gaps = slides.Single(slide => slide.Title == "Top risks and skill gaps");
        gaps.Texts.ShouldContain("Go");
        gaps.AllText.ShouldContain("hire", Case.Insensitive);
    }

    [Fact]
    public async Task Without_a_model_the_deck_is_still_made_with_fixed_wording_and_says_so_in_the_header()
    {
        using WebApplicationFactory<Program> planning = HostFor(SampleScenario.Harbourview);
        using HttpClient planner = planning.CreateClient();
        (string projectId, _) = await PlanAsync(planner, Harbourview);
        using HttpClient noModel = factory.CreateClient();

        using HttpResponseMessage response = await GetDeckAsync(noModel, projectId, "executive");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.GetValues(DeckNarrativeHeader).ShouldBe(["Fallback"]);
        DeckReader.Read(await response.Content.ReadAsByteArrayAsync(Cancellation)).Count.ShouldBeGreaterThan(2);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?tone=casual")]
    [InlineData("?tone=1")]
    public async Task A_missing_or_unknown_tone_is_a_validation_problem_on_tone(string query)
    {
        using WebApplicationFactory<Program> host = HostFor(SampleScenario.Harbourview);
        using HttpClient client = host.CreateClient();
        (string projectId, _) = await PlanAsync(client, Harbourview);
        string versionId = (await LatestPlanAsync(client, projectId)).RequiredString("versionId");

        using HttpResponseMessage response = await client.GetAsync(Route($"{ProjectsRoute}/{projectId}/plan-versions/{versionId}/deck{query}"), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("errors").TryGetProperty("tone", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task An_unknown_version_or_project_is_not_found()
    {
        using WebApplicationFactory<Program> host = HostFor(SampleScenario.Harbourview);
        using HttpClient client = host.CreateClient();
        (string projectId, _) = await PlanAsync(client, Harbourview);

        using HttpResponseMessage noVersion = await GetDeckAsync(client, projectId, "executive", Guid.NewGuid().ToString());
        using HttpResponseMessage noProject = await GetDeckAsync(client, Guid.NewGuid().ToString(), "executive", Guid.NewGuid().ToString());

        noVersion.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        noProject.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_host_without_the_deck_add_on_answers_503_with_its_code()
    {
        using WebApplicationFactory<Program> planning = HostFor(SampleScenario.Harbourview);
        using HttpClient planner = planning.CreateClient();
        (string projectId, _) = await PlanAsync(planner, Harbourview);
        string versionId = (await LatestPlanAsync(planner, projectId)).RequiredString("versionId");
        using WebApplicationFactory<Program> withoutAddOn = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDeckGenerator>();
            services.AddSingleton<IDeckGenerator, DeckExportNotInstalled>();
        }));
        using HttpClient client = withoutAddOn.CreateClient();

        using HttpResponseMessage response = await GetDeckAsync(client, projectId, "executive", versionId);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await ReadAsync(response)).RequiredString("code").ShouldBe("Plans.DeckExportNotAvailable");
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

    /// <summary>Asks for the deck of the latest plan version of the project, or of the version given.</summary>
    private static async Task<HttpResponseMessage> GetDeckAsync(HttpClient client, string projectId, string tone, string? versionId = null)
    {
        string version = versionId ?? (await LatestPlanAsync(client, projectId)).RequiredString("versionId");

        return await client.GetAsync(Route($"{ProjectsRoute}/{projectId}/plan-versions/{version}/deck?tone={tone}"), Cancellation);
    }

    private static async Task<IReadOnlyList<DeckSlideText>> ReadDeckAsync(HttpClient client, string projectId, string tone)
    {
        using HttpResponseMessage response = await GetDeckAsync(client, projectId, tone);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return DeckReader.Read(await response.Content.ReadAsByteArrayAsync(Cancellation));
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
