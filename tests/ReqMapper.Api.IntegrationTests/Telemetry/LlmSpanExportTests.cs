using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Api.IntegrationTests.Planning;
using ReqMapper.Api.IntegrationTests.SkillAliases;
using static ReqMapper.Api.IntegrationTests.Planning.SamplePlanningApiCalls;
using static ReqMapper.Api.IntegrationTests.Plans.PlanApiCalls;
using static ReqMapper.Api.IntegrationTests.Projects.ProjectApiCalls;

namespace ReqMapper.Api.IntegrationTests.Telemetry;

/// <summary>
/// Every LLM call is one exported span that names its agent, its model and its tokens (ADR 0052). These tests run the
/// real OpenTelemetry pipeline and the real client stack over a fake network, because tests that sample everything or
/// replace the chat client cannot see a sampler that drops spans.
/// </summary>
public sealed class LlmSpanExportTests(ReqMapperApiFactory factory) : IClassFixture<ReqMapperApiFactory>
{
    private const string Ledgerline = "ledgerline-payments-requirements.pdf";
    private const string AgentTag = "gen_ai.agent.name";
    private const string RequestModelTag = "gen_ai.request.model";
    private const string InputTokensTag = "gen_ai.usage.input_tokens";
    private const string OutputTokensTag = "gen_ai.usage.output_tokens";

    [Fact]
    public async Task A_what_if_call_outside_a_planning_run_exports_a_chat_span_for_its_agent()
    {
        using ExportedTelemetryHost telemetry = new();
        using WebApplicationFactory<Program> host = telemetry.Create(factory, new ScenarioLlmNetwork(SampleScenario.Harbourview), configure: UseGatedWorkflow);
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, $"What-if span {Guid.NewGuid():N}");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");

        await client.PostAsJsonAsync(Route($"{VersionsRoute(projectId)}/{versionId}/what-if/parse"), new { message = "Rahul is away for two weeks" }, Cancellation);

        telemetry.ChatSpans.ShouldContain(span => AgentOf(span) == AgentNames.WhatIfParser);
    }

    [Fact]
    public async Task A_swap_suggestion_call_exports_a_chat_span_for_its_agent_without_the_message_text()
    {
        const string Message = "marker-message-xyzzy";
        GatedPlanningWorkflow workflow = new();
        using ExportedTelemetryHost telemetry = new();
        using WebApplicationFactory<Program> host = telemetry.Create(
            factory, new ScenarioLlmNetwork(SampleScenario.Harbourview), configure: services =>
            {
                services.RemoveAll<IPlanningWorkflow>();
                services.AddSingleton<IPlanningWorkflow>(workflow);
            });
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, $"Swap span {Guid.NewGuid():N}");
        string documentId = await UploadAcceptedAsync(client, projectId, "spec.md", "# Data\n\nUse PostgreSQL.\n");
        await ReadProgressUntilClosedAsync(client, projectId, documentId);
        string runId = (await ReadAsync(await client.PostAsync(Route(RunsRoute(projectId)), content: null, Cancellation))).RequiredString("runId");
        workflow.Release();
        await WaitUntilAwaitingReviewAsync(client, projectId);

        await client.PostAsJsonAsync(
            Route($"{RunsRoute(projectId)}/{runId}/blueprint/swap-suggestions"), new { layer = "Backend", message = Message }, Cancellation);

        Activity span = telemetry.ChatSpans.First(span => AgentOf(span) == AgentNames.SwapSuggester);
        span.GetTagItem(RequestModelTag).ShouldBeOfType<string>().ShouldNotBeNullOrWhiteSpace();
        string exported = string.Join(
            "|", span.TagObjects.Select(tag => tag.Value?.ToString()).Concat(span.Events.SelectMany(item => item.Tags.Select(tag => tag.Value?.ToString()))));
        exported.ShouldNotContain(Message);
    }

    [Fact]
    public async Task Each_on_demand_agent_exports_a_chat_span_named_for_it_with_model_and_tokens()
    {
        using ExportedTelemetryHost telemetry = new();
        using WebApplicationFactory<Program> host = telemetry.Create(factory, new ScenarioLlmNetwork(SampleScenario.Harbourview), configure: UseGatedWorkflow);
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, $"On-demand spans {Guid.NewGuid():N}");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");
        string version = $"{VersionsRoute(projectId)}/{versionId}";

        await client.PostAsJsonAsync(Route($"{version}/what-if/parse"), new { message = "Rahul is away for two weeks" }, Cancellation);
        await client.PostAsync(Route($"{version}/commentary"), content: null, Cancellation);
        await client.PostAsync(Route($"{SkillAliasApiCalls.GroupsRoute}/suggestions"), content: null, Cancellation);
        await client.GetAsync(Route($"{version}/deck?tone=executive"), Cancellation);

        foreach (string agent in new[] { AgentNames.WhatIfParser, AgentNames.ResourceMatcher, AgentNames.SkillAliasSuggester, AgentNames.Presentation })
        {
            Activity span = telemetry.ChatSpans.First(span => AgentOf(span) == agent);
            span.GetTagItem(RequestModelTag).ShouldBeOfType<string>().ShouldNotBeNullOrWhiteSpace();
            span.GetTagItem(InputTokensTag).ShouldBe(ScenarioLlmNetwork.PromptTokens, agent);
            span.GetTagItem(OutputTokensTag).ShouldBe(ScenarioLlmNetwork.CompletionTokens, agent);
        }
    }

    [Fact]
    public async Task A_planning_run_exports_a_chat_span_per_agent_with_model_tokens_and_the_trace_of_the_run()
    {
        using ExportedTelemetryHost telemetry = new();
        using WebApplicationFactory<Program> host = telemetry.Create(factory, new ScenarioLlmNetwork(SampleScenario.Ledgerline));
        using HttpClient client = host.CreateClient();

        (_, string runId) = await PlanAsync(client, Ledgerline);

        ActivityTraceId runTrace = TraceIdOfRun(Guid.Parse(runId));
        Activity[] runSpans = [.. telemetry.ChatSpans.Where(span => span.TraceId == runTrace)];
        runSpans.ShouldNotBeEmpty("a run hangs under the remote, recorded parent, so its chat spans are exported");
        string[] agents = [AgentNames.RequirementsAnalyst, AgentNames.SolutionArchitect, AgentNames.TaskDecomposer, AgentNames.GapRiskReviewer];
        foreach (string agent in agents)
        {
            Activity[] spans = [.. runSpans.Where(span => AgentOf(span) == agent)];
            spans.ShouldNotBeEmpty(agent);
            spans.ShouldAllBe(span => !string.IsNullOrWhiteSpace(span.GetTagItem(RequestModelTag) as string), agent);
            spans.ShouldAllBe(span => span.GetTagItem(InputTokensTag) != null && span.GetTagItem(OutputTokensTag) != null, agent);
        }
    }

    // The trace ID of a run is its run ID (architecture.md, "Tracing a planning run"). Telemetry is process-wide,
    // so the test picks its own run out of the spans other test hosts export at the same time.
    private static ActivityTraceId TraceIdOfRun(Guid runId)
    {
        Span<byte> bytes = stackalloc byte[16];
        runId.TryWriteBytes(bytes, bigEndian: true, out _);

        return ActivityTraceId.CreateFromBytes(bytes);
    }

    private static async Task WaitUntilAwaitingReviewAsync(HttpClient client, string projectId)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        while (true)
        {
            JsonElement run = await ReadAsync(await client.GetAsync(Route($"{RunsRoute(projectId)}/latest"), timeout.Token));
            if (run.GetProperty("status").GetString() == "AwaitingBlueprintReview")
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50), timeout.Token);
        }
    }

    private static string? AgentOf(Activity span) => span.GetTagItem(AgentTag) as string;

    private static void UseGatedWorkflow(IServiceCollection services)
    {
        services.RemoveAll<IPlanningWorkflow>();
        services.AddSingleton<IPlanningWorkflow>(new GatedPlanningWorkflow());
    }
}
