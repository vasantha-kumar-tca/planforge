using ReqMapper.Agents.Abstractions.ExternalTools;
using ReqMapper.Agents.ExternalTools;

namespace ReqMapper.Agents.Tests.ExternalTools;

public sealed class ExternalReferenceVerifierTests
{
    private const string Page = "https://learn.microsoft.com/en-us/azure/app-service/overview";

    private static ExternalToolCallRecord Returned(string url, ExternalCallOutcome outcome = ExternalCallOutcome.Succeeded) =>
        new("MicrosoftLearn", "docs_search", outcome, [new Uri(url)]);

    private static ProposedExternalReference Cite(string url, string title = "App Service") => new(url, title);

    private static IReadOnlyList<ExternalReference> Verify(ProposedExternalReference[] proposed, ExternalToolCallRecord[] calls, int max = 3) =>
        ExternalReferenceVerifier.Verify(proposed, calls, max);

    [Fact]
    public void A_url_a_tool_returned_in_the_step_is_kept_with_its_source()
    {
        ExternalReference kept = Verify([Cite(Page)], [Returned(Page)]).ShouldHaveSingleItem();

        kept.SourceName.ShouldBe("MicrosoftLearn");
        kept.Title.ShouldBe("App Service");
        kept.Url.AbsoluteUri.ShouldBe(Page);
    }

    [Fact]
    public void A_url_no_tool_returned_is_dropped()
    {
        Verify([Cite("https://learn.microsoft.com/invented")], [Returned(Page)]).ShouldBeEmpty();
    }

    [Fact]
    public void Nothing_is_kept_when_no_tool_was_called()
    {
        Verify([Cite(Page)], []).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_call_that_did_not_succeed_vouches_for_nothing(bool rejected)
    {
        ExternalCallOutcome outcome = rejected ? ExternalCallOutcome.Rejected : ExternalCallOutcome.Failed;

        Verify([Cite(Page)], [Returned(Page, outcome)]).ShouldBeEmpty();
    }

    [Fact]
    public void A_fragment_and_the_case_of_the_host_do_not_matter_but_the_path_and_query_do()
    {
        Verify([Cite("https://LEARN.microsoft.com/en-us/azure/app-service/overview#intro")], [Returned(Page)]).ShouldHaveSingleItem();
        Verify([Cite(Page + "?view=x")], [Returned(Page)]).ShouldBeEmpty();
    }

    [Fact]
    public void An_http_url_is_dropped_even_when_a_tool_returned_the_same_address()
    {
        Verify([Cite("http://learn.microsoft.com/en-us/azure/app-service/overview")], [Returned(Page)]).ShouldBeEmpty();
    }

    [Fact]
    public void A_url_cited_twice_is_kept_once()
    {
        Verify([Cite(Page), Cite(Page + "#x")], [Returned(Page)]).ShouldHaveSingleItem();
    }

    [Fact]
    public void No_more_than_the_maximum_is_kept()
    {
        string[] pages = [.. Enumerable.Range(1, 5).Select(number => $"https://learn.microsoft.com/p{number}")];

        IReadOnlyList<ExternalReference> kept = Verify([.. pages.Select(page => Cite(page))], [.. pages.Select(page => Returned(page))], max: 3);

        kept.Count.ShouldBe(3);
    }

    [Fact]
    public void A_missing_title_falls_back_to_the_url_and_a_long_title_is_cut()
    {
        IReadOnlyList<ExternalReference> kept = Verify(
            [Cite(Page, " "), Cite("https://learn.microsoft.com/p2", new string('t', 500))],
            [Returned(Page), Returned("https://learn.microsoft.com/p2")]);

        kept[0].Title.ShouldBe(Page);
        kept[1].Title.Length.ShouldBe(ExternalReferenceVerifier.MaxTitleCharacters);
    }
}
