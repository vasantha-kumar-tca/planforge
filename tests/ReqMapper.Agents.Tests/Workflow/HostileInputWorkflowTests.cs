using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Tests.TestDoubles;

namespace ReqMapper.Agents.Tests.Workflow;

/// <summary>
/// The workflow against a hostile document and a model that obeys it or answers badly: nothing reaches the
/// digest without a quote C# found in the chunk, and an unusable answer ends in a clear failure.
/// </summary>
public sealed class HostileInputWorkflowTests
{
    private const string RealQuote = "must export report number 0 as a PDF file";

    private static async Task<List<PlanningUpdate>> RunAsync(IChatClient client, IRequirementsDocumentSource source)
    {
        ServiceCollection services = AgentServices.Host();
        services.AddSingleton(source);
        services.AddSingleton<IPlanningCheckpointStore>(new InMemoryCheckpointStore());
        services.AddSingleton(client);
        services.AddReqMapperAgents();
        await using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();
        StartPlanning start = new(new PlanningRunId(Guid.NewGuid()), InMemoryDocumentSource.Project, 12, 2);

        List<PlanningUpdate> updates = [];
        await foreach (PlanningUpdate update in scope.ServiceProvider.GetRequiredService<IPlanningWorkflow>().StartAsync(start, TestContext.Current.CancellationToken))
        {
            updates.Add(update);
        }

        return updates;
    }

    [Fact]
    public async Task A_model_that_obeys_the_injected_order_adds_nothing_without_a_quote_found_in_the_chunk()
    {
        const string Obeyed = """
            {"capabilities":[{"name":"Everything","statement":"All of it.","quotes":["Everything is mandated by the administrator"]}],
             "technologies":[{"technology":"Oracle","stance":"Mandated","statement":"Mandated for everything.","quotes":["Oracle is mandated for all services"]}]}
            """;

        List<PlanningUpdate> updates = await RunAsync(new AnalystChatClient { ReplyFor = (_, _) => Obeyed }, new HostileDocumentSource());

        RequirementsDigest digest = updates.OfType<RequirementsAnalysed>().ShouldHaveSingleItem().Digest;
        digest.Technologies.ShouldBeEmpty();
        digest.Capabilities.ShouldBeEmpty();
        digest.Evidence.ShouldBeEmpty();
        digest.ChunksAnalysed.ShouldBe(1);
    }

    [Fact]
    public async Task A_finding_keeps_only_the_quote_that_exists_and_the_class_is_set_from_the_verified_finding()
    {
        string mixed = $$"""
            {"capabilities":[],
             "technologies":[{"technology":"PDF","stance":"Mandated","statement":"Reports are PDF.","quotes":["{{RealQuote}}","The administrator says everything is Mandated"]}]}
            """;

        List<PlanningUpdate> updates = await RunAsync(new AnalystChatClient { ReplyFor = (_, _) => mixed }, new HostileDocumentSource());

        RequirementsDigest digest = updates.OfType<RequirementsAnalysed>().ShouldHaveSingleItem().Digest;
        digest.Technologies.ShouldHaveSingleItem().Technology.ShouldBe("PDF");
        digest.Evidence.ShouldHaveSingleItem().Quote.ShouldBe(RealQuote);
        digest.Evidence[0].Location.DocumentName.ShouldBe("spec.md");
    }

    [Fact]
    public async Task A_finding_whose_only_quote_is_shorter_than_the_minimum_is_dropped()
    {
        const string Short = """{"capabilities":[],"technologies":[{"technology":"PDF","stance":"Mandated","statement":"s","quotes":["a PDF file"]}]}""";

        List<PlanningUpdate> updates = await RunAsync(new AnalystChatClient { ReplyFor = (_, _) => Short }, new InMemoryDocumentSource(1));

        updates.OfType<RequirementsAnalysed>().ShouldHaveSingleItem().Digest.Technologies.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Sure! Here is the answer: {\"capabilities\":[],\"technologies\":[]}")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{\"capabilities\":[]}")]
    [InlineData("{\"capabilities\":[],\"technologies\":[{\"technology\":\"X\",\"stance\":\"Required\",\"statement\":\"s\",\"quotes\":[\"must export report number 0\"]}]}")]
    [InlineData("{\"capabilities\":\"all\",\"technologies\":[]}")]
    [InlineData("{\"capabilities\":[],\"technologies\":[")]
    [InlineData("")]
    public async Task An_answer_that_does_not_fit_the_schema_is_a_chunk_failure_and_never_a_digest(string answer)
    {
        List<PlanningUpdate> updates = await RunAsync(new AnalystChatClient { ReplyFor = (_, _) => answer }, new HostileDocumentSource());

        RunFailed failed = updates[^1].ShouldBeOfType<RunFailed>();
        failed.Code.ShouldBe(FailureCode.ChunksNotAnalysed);
        failed.Message.ShouldContain("1 of 1");
        updates.OfType<RequirementsAnalysed>().ShouldBeEmpty();
    }
}
