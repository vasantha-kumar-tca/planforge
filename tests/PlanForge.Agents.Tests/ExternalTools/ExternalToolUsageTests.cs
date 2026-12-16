using Microsoft.Extensions.AI;
using PlanForge.Agents.Abstractions.ExternalTools;
using PlanForge.Agents.Abstractions.Streaming;
using PlanForge.Agents.ExternalTools;

namespace PlanForge.Agents.Tests.ExternalTools;

public sealed class ExternalToolUsageTests
{
    private const string Agent = "SolutionArchitect";

    private static ExternalToolCallRecord Call(ExternalCallOutcome outcome, string source = "MicrosoftLearn") =>
        new(source, "docs_search", outcome, [], outcome == ExternalCallOutcome.Rejected ? ExternalCallRefusal.UrlNotAllowed : null);

    private static ExternalToolSet SetWith(params string[] sources) =>
        new([.. sources.Select(source => new ExternalTool(source, AIFunctionFactory.Create(() => "x", "docs_search"), []))], []);

    [Fact]
    public void An_agent_with_no_tools_and_no_unavailable_source_has_no_usage()
    {
        ExternalToolUsageBuilder.Build(Agent, ExternalToolSet.Empty, []).ShouldBeNull();
    }

    [Fact]
    public void Counts_equal_the_ledger_with_refused_and_failed_as_subsets_of_calls()
    {
        IReadOnlyList<ExternalToolCallRecord> calls =
        [
            Call(ExternalCallOutcome.Succeeded),
            Call(ExternalCallOutcome.Succeeded),
            Call(ExternalCallOutcome.Rejected),
            Call(ExternalCallOutcome.Failed),
        ];

        ExternalToolUsage usage = ExternalToolUsageBuilder.Build(Agent, SetWith("MicrosoftLearn"), calls).ShouldNotBeNull();

        usage.AgentName.ShouldBe(Agent);
        usage.Sources.ShouldHaveSingleItem().ShouldBe(new ExternalSourceUsage("MicrosoftLearn", 4, 1, 1, Unavailable: false));
    }

    [Fact]
    public void A_source_the_agent_had_but_did_not_call_shows_zero_calls()
    {
        ExternalToolUsage usage = ExternalToolUsageBuilder.Build(Agent, SetWith("MicrosoftLearn"), []).ShouldNotBeNull();

        usage.Sources.ShouldHaveSingleItem().ShouldBe(new ExternalSourceUsage("MicrosoftLearn", 0, 0, 0, false));
    }

    [Fact]
    public void An_unreachable_source_is_unavailable_with_no_calls()
    {
        ExternalToolSet set = new([], ["MicrosoftLearn"]);

        ExternalToolUsage usage = ExternalToolUsageBuilder.Build(Agent, set, []).ShouldNotBeNull();

        usage.Sources.ShouldHaveSingleItem().ShouldBe(new ExternalSourceUsage("MicrosoftLearn", 0, 0, 0, true));
    }

    [Fact]
    public void Two_rounds_are_summed_per_source_and_unavailable_stays_set()
    {
        ExternalToolUsage first = new(Agent, [new ExternalSourceUsage("MicrosoftLearn", 2, 1, 0, false), new ExternalSourceUsage("Other", 1, 0, 0, false)]);
        ExternalToolUsage second = new(Agent, [new ExternalSourceUsage("MicrosoftLearn", 3, 0, 2, true)]);

        ExternalToolUsage total = first.Add(second);

        total.Sources.ShouldBe([new ExternalSourceUsage("MicrosoftLearn", 5, 1, 2, true), new ExternalSourceUsage("Other", 1, 0, 0, false)]);
    }

    [Fact]
    public void A_source_that_only_the_second_round_has_is_added()
    {
        ExternalToolUsage total = new ExternalToolUsage(Agent, []).Add(new ExternalToolUsage(Agent, [new ExternalSourceUsage("S", 1, 0, 0, false)]));

        total.Sources.ShouldHaveSingleItem().SourceName.ShouldBe("S");
    }
}
