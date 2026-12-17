using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PlanForge.Agents.Abstractions;
using PlanForge.Agents.Abstractions.ExternalTools;
using PlanForge.Agents.Abstractions.Risk;
using PlanForge.Agents.Agents;
using PlanForge.Agents.Agents.SkillAliasSuggester;
using PlanForge.Agents.Agents.SolutionArchitect;
using PlanForge.Agents.Blueprint;
using PlanForge.Agents.Tests.TestData;
using PlanForge.Agents.Tests.TestDoubles;

namespace PlanForge.Agents.Tests.ExternalTools;

/// <summary>The Gap and Risk Reviewer with a fake external source: tool call, ledger, verifier and flags together, no server and no model.</summary>
public sealed class ExternalToolAgentStepTests
{
    private const string Returned = "https://learn.microsoft.com/en-us/azure/architecture/guide";
    private const string Invented = "https://learn.microsoft.com/en-us/invented";

    private static readonly string[] _allowedHosts = [GuardedTool.Host];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static ExternalTool SearchTool(Func<string, string> body) =>
        new("MicrosoftLearn", AIFunctionFactory.Create(body, "docs_search", "Searches the docs."), _allowedHosts);

    private static string Narrative(string findingId, string references = "") =>
        $$"""{"findingId":"{{findingId}}","text":"It puts delivery at risk.","recommendation":null,"memberId":null,"externalReferences":[{{references}}]}""";

    private static string Cite(string url) => $$"""{"url":"{{url}}","title":"A page"}""";

    private static string Answer(string firstReferences) =>
        $$"""{"narratives":[{{Narrative("R1", firstReferences).Replace("\"recommendation\":null", "\"recommendation\":\"Hire\"")}},{{Narrative("R2")}},{{Narrative("R3")}},{{Narrative("R4")}},{{Narrative("R5")}},{{Narrative("R6")}}]}""";

    private static async Task<RiskReviewResult> ReviewAsync(ScriptedChatClient client, IExternalToolSource? source, Action<PlanForgeAgentsOptions>? configure = null)
    {
        using ServiceProvider provider = AgentServices.Build(
            client,
            configure,
            services =>
            {
                if (source is not null)
                {
                    services.AddSingleton(source);
                }
            });

        return await provider.GetRequiredService<IRiskReviewer>().ReviewAsync(RiskBuilder.DemoPlan.Request, textSink: null, callSink: null, Token);
    }

    [Fact]
    public async Task The_review_carries_the_usage_of_the_calls_the_step_made()
    {
        FakeExternalToolSource source = new([SearchTool(query => $"Guide for {query}: {Returned}")]);
        ScriptedChatClient client = new ScriptedChatClient().CallTool("MicrosoftLearn_docs_search", "azure").Reply(Answer(string.Empty));

        RiskReviewResult result = await ReviewAsync(client, source);

        ExternalToolUsage usage = result.Review.ShouldNotBeNull().ExternalTools.ShouldNotBeNull();
        usage.AgentName.ShouldBe(AgentNames.GapRiskReviewer);
        usage.Sources.ShouldBe([new ExternalSourceUsage("MicrosoftLearn", 1, 0, 0, false)]);
    }

    [Fact]
    public async Task A_review_without_an_external_source_has_no_usage()
    {
        RiskReviewResult result = await ReviewAsync(ScriptedChatClient.Replying(Answer(string.Empty)), source: null);

        result.Review.ShouldNotBeNull().ExternalTools.ShouldBeNull();
    }

    [Fact]
    public async Task A_page_the_tool_returned_in_the_same_step_is_kept_as_a_reference()
    {
        FakeExternalToolSource source = new([SearchTool(query => $"Guide for {query}: {Returned}")]);
        ScriptedChatClient client = new ScriptedChatClient().CallTool("MicrosoftLearn_docs_search", "azure").Reply(Answer(Cite(Returned)));

        RiskReviewResult result = await ReviewAsync(client, source);

        ExternalReference reference = result.Review.ShouldNotBeNull().Narratives.First(narrative => narrative.FindingId == "R1").ExternalReferences.ShouldHaveSingleItem();
        reference.Url.AbsoluteUri.ShouldBe(Returned);
        reference.SourceName.ShouldBe("MicrosoftLearn");
        result.ExternalToolsUnavailable.ShouldBeFalse();
        source.Disposed.ShouldBe(1);
    }

    [Fact]
    public async Task A_page_no_tool_returned_is_dropped_and_the_narrative_stays()
    {
        FakeExternalToolSource source = new([SearchTool(query => $"Guide for {query}: {Returned}")]);
        ScriptedChatClient client = new ScriptedChatClient().CallTool("MicrosoftLearn_docs_search", "azure").Reply(Answer(Cite(Invented)));

        RiskReviewResult result = await ReviewAsync(client, source);

        RiskNarrative narrative = result.Review.ShouldNotBeNull().Narratives.First(item => item.FindingId == "R1");
        narrative.ExternalReferences.ShouldBeEmpty();
        narrative.Recommendation.ShouldBe(RecommendationKind.Hire);
    }

    [Fact]
    public async Task A_page_cited_without_calling_any_tool_is_dropped()
    {
        FakeExternalToolSource source = new([SearchTool(query => $"Guide for {query}: {Returned}")]);
        ScriptedChatClient client = ScriptedChatClient.Replying(Answer(Cite(Returned)));

        RiskReviewResult result = await ReviewAsync(client, source);

        result.Review.ShouldNotBeNull().Narratives.SelectMany(narrative => narrative.ExternalReferences).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_tool_that_throws_flags_the_step_unavailable_and_the_review_still_completes()
    {
        FakeExternalToolSource source = new([SearchTool(query => throw new HttpRequestException($"down {query}"))]);
        ScriptedChatClient client = new ScriptedChatClient().CallTool("MicrosoftLearn_docs_search", "azure").Reply(Answer(string.Empty));

        RiskReviewResult result = await ReviewAsync(client, source);

        result.Outcome.ShouldBe(RiskReviewOutcome.Completed);
        result.ExternalToolsUnavailable.ShouldBeTrue();
    }

    [Fact]
    public async Task A_source_that_could_not_connect_flags_the_step_unavailable()
    {
        FakeExternalToolSource source = new(unavailableSources: ["MicrosoftLearn"]);

        RiskReviewResult result = await ReviewAsync(ScriptedChatClient.Replying(Answer(string.Empty)), source);

        result.Outcome.ShouldBe(RiskReviewOutcome.Completed);
        result.ExternalToolsUnavailable.ShouldBeTrue();
    }

    [Fact]
    public async Task Without_a_host_source_nothing_changes()
    {
        ScriptedChatClient client = ScriptedChatClient.Replying(Answer(string.Empty));

        RiskReviewResult result = await ReviewAsync(client, source: null);

        result.ExternalToolsUnavailable.ShouldBeFalse();
        (client.Requests.ShouldHaveSingleItem().Options?.Tools ?? []).ShouldBeEmpty();
    }

    [Fact]
    public async Task The_model_sees_the_tool_under_the_source_and_tool_name()
    {
        FakeExternalToolSource source = new([SearchTool(_ => "text")]);
        ScriptedChatClient client = ScriptedChatClient.Replying(Answer(string.Empty));

        await ReviewAsync(client, source);

        client.Requests.ShouldHaveSingleItem().Options.ShouldNotBeNull().Tools.ShouldNotBeNull().Select(tool => tool.Name).ShouldBe(["MicrosoftLearn_docs_search"]);
    }

    [Fact]
    public async Task A_step_with_more_calls_than_the_budget_runs_only_the_budget()
    {
        int reached = 0;
        FakeExternalToolSource source = new([SearchTool(query =>
        {
            reached++;

            return query;
        })]);
        ScriptedChatClient client = new ScriptedChatClient()
            .CallTool("MicrosoftLearn_docs_search", "a")
            .CallTool("MicrosoftLearn_docs_search", "b")
            .CallTool("MicrosoftLearn_docs_search", "c")
            .Reply(Answer(string.Empty));

        await ReviewAsync(client, source, options => options.ExternalTools.MaxCallsPerStep = 2);

        reached.ShouldBe(2);
    }

    [Fact]
    public async Task The_risk_reviewer_keeps_the_base_budget_when_the_architect_scales()
    {
        int reached = 0;
        FakeExternalToolSource source = new([SearchTool(query =>
        {
            reached++;

            return query;
        })]);
        ScriptedChatClient client = new ScriptedChatClient()
            .CallTool("MicrosoftLearn_docs_search", "a")
            .CallTool("MicrosoftLearn_docs_search", "b")
            .CallTool("MicrosoftLearn_docs_search", "c")
            .Reply(Answer(string.Empty));

        await ReviewAsync(client, source, options => { options.ExternalTools.MaxCallsPerStep = 2; options.ExternalTools.CallsPerExpectedChoice = 3; });

        reached.ShouldBe(2);
    }

    [Fact]
    public async Task The_solution_architect_gets_the_scaled_budget_and_stops_at_it()
    {
        int reached = 0;
        FakeExternalToolSource source = new([SearchTool(query =>
        {
            reached++;

            return query;
        })]);
        ScriptedChatClient client = new();
        for (int call = 0; call < 12; call++)
        {
            client.CallTool("MicrosoftLearn_docs_search", $"q{call}");
        }

        client.Reply(ArchitectChatClient.ValidAnswer);
        using ServiceProvider provider = AgentServices.Build(configure: options => options.ExternalTools.CallsPerExpectedChoice = 2, configureServices: services => services.AddSingleton<IExternalToolSource>(source));
        PoolSkillIndex pool = new(PoolBuilder.DemoTeam.Snapshot, [PoolBuilder.DemoTeam.DotNetFamily], new UpperCaseSkillNameNormaliser());

        await provider.GetRequiredService<SolutionArchitectStep>()
            .ProposeAsync(client, DigestBuilder.Sample, pool, [], textSink: null, callSink: null, firstCallNumber: 1, Token);

        reached.ShouldBe(5 + (2 * DigestBuilder.Sample.Capabilities.Count));
    }

    [Fact]
    public async Task The_source_is_asked_for_the_reviewer_by_name()
    {
        FakeExternalToolSource source = new();

        await ReviewAsync(ScriptedChatClient.Replying(Answer(string.Empty)), source);

        source.AskedFor.ShouldBe([AgentNames.GapRiskReviewer]);
    }

    [Fact]
    public async Task An_agent_that_does_not_accept_external_tools_never_reaches_the_source()
    {
        FakeExternalToolSource source = new([SearchTool(_ => "text")]);
        AgentStepRunner runner = new(
            Options.Create(new PlanForgeAgentsOptions()), source, TimeProvider.System, NullLoggerFactory.Instance, NullLogger<AgentStepRunner>.Instance);
        ScriptedChatClient client = ScriptedChatClient.Replying("""{"groups":[{"canonicalName":".NET","aliases":["C#"]}]}""");
        AgentStep<AliasProposal> step = new(AgentNames.SkillAliasSuggester, client, "You are a test agent.", "the user message", AgentsJsonContext.Default.AliasProposal);

        AgentStepResult<AliasProposal> result = await runner.RunAsync(step, Token);

        result.Succeeded.ShouldBeTrue();
        source.AskedFor.ShouldBeEmpty();
        (client.Requests.ShouldHaveSingleItem().Options?.Tools ?? []).ShouldBeEmpty();
    }

    [Fact]
    public async Task The_set_is_released_when_the_model_fails()
    {
        FakeExternalToolSource source = new([SearchTool(query => query)]);
        AgentStepRunner runner = new(
            Options.Create(new PlanForgeAgentsOptions()), source, TimeProvider.System, NullLoggerFactory.Instance, NullLogger<AgentStepRunner>.Instance);
        AgentStep<BlueprintProposal> step = new(
            AgentNames.SolutionArchitect, ScriptedChatClient.Failing(new HttpRequestException("model down")), "x", "x", AgentsJsonContext.Default.BlueprintProposal);

        await Should.ThrowAsync<HttpRequestException>(() => runner.RunAsync(step, Token));

        source.Disposed.ShouldBe(1);
    }

    [Fact]
    public async Task A_tool_name_that_repeats_an_in_process_tool_fails_the_step_at_once()
    {
        FakeExternalToolSource source = new([new ExternalTool("MicrosoftLearn", AIFunctionFactory.Create(() => "x", "docs_search"), _allowedHosts)]);
        AgentStepRunner runner = new(
            Options.Create(new PlanForgeAgentsOptions()), source, TimeProvider.System, NullLoggerFactory.Instance, NullLogger<AgentStepRunner>.Instance);
        AgentStep<BlueprintProposal> step = new(
            AgentNames.SolutionArchitect, ScriptedChatClient.Replying("{}"), "x", "x", AgentsJsonContext.Default.BlueprintProposal)
        {
            Tools = [AIFunctionFactory.Create(() => "y", "MicrosoftLearn_docs_search")],
        };

        await Should.ThrowAsync<InvalidOperationException>(() => runner.RunAsync(step, Token));

        source.Disposed.ShouldBe(1);
    }
}
