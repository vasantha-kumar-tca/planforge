using Microsoft.Extensions.Options;
using PlanForge.Agents.Analysis;

namespace PlanForge.Agents.Tests.Analysis;

public sealed class QuoteVerifierTests
{
    private static readonly QuoteVerifier _verifier = new(Options.Create(new PlanForgeAgentsOptions()));

    private static string Chunk(string text) => WhitespaceNormaliser.Normalise(text);

    [Fact]
    public void A_quote_copied_from_the_chunk_is_verified()
    {
        _verifier.TryVerify("must export reports", Chunk("The system must export reports as PDF."), out string quote).ShouldBeTrue();

        quote.ShouldBe("must export reports");
    }

    [Theory]
    [InlineData("must   export\treports")]
    [InlineData("must export\r\nreports")]
    [InlineData("must export reports")]
    public void Whitespace_differences_do_not_matter(string quoted)
    {
        _verifier.TryVerify(quoted, Chunk("The system must export\n  reports as PDF."), out string quote).ShouldBeTrue();

        quote.ShouldBe("must export reports");
    }

    [Fact]
    public void The_offset_of_a_verified_quote_is_where_it_starts_in_the_normalised_chunk()
    {
        _verifier.TryVerify("must export reports", Chunk("The system must export reports as PDF."), out _, out int offset).ShouldBeTrue();

        offset.ShouldBe(11);
    }

    [Theory]
    [InlineData("  \n lead and  trail  ", 0)]
    [InlineData("a\r\n\r\nb c", 3)]
    [InlineData("a\r\n\r\nb c", 1)]
    [InlineData("one   two", 4)]
    public void An_offset_in_the_normalised_text_maps_back_to_its_character_in_the_original(string original, int normalisedOffset)
    {
        string normalised = WhitespaceNormaliser.Normalise(original);
        int originalOffset = WhitespaceNormaliser.OriginalOffset(original, normalisedOffset);

        if (char.IsWhiteSpace(original[originalOffset]))
        {
            normalised[normalisedOffset].ShouldBe(' ');
        }
        else
        {
            original[originalOffset].ShouldBe(normalised[normalisedOffset]);
        }
    }

    [Fact]
    public void A_quote_that_is_not_evidence_has_no_offset()
    {
        _verifier.TryVerify("must import invoices", Chunk("The system must export reports."), out _, out int offset).ShouldBeFalse();

        offset.ShouldBe(-1);
    }

    [Fact]
    public void A_different_case_is_not_the_same_text()
    {
        _verifier.TryVerify("MUST EXPORT REPORTS", Chunk("The system must export reports."), out _).ShouldBeFalse();
    }

    [Fact]
    public void A_quote_that_is_not_in_the_chunk_is_rejected_and_gives_no_text()
    {
        _verifier.TryVerify("must import invoices", Chunk("The system must export reports."), out string quote).ShouldBeFalse();

        quote.ShouldBeEmpty();
    }

    [Fact]
    public void A_quote_shorter_than_the_minimum_is_rejected()
    {
        _verifier.TryVerify("must export", Chunk("The system must export reports."), out _).ShouldBeFalse();
    }

    [Fact]
    public void A_quote_longer_than_the_maximum_is_rejected()
    {
        string text = new('a', new PlanForgeAgentsOptions().MaxQuoteCharacters + 1);

        _verifier.TryVerify(text, Chunk(text), out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData(11, false)]
    [InlineData(12, true)]
    [InlineData(13, true)]
    [InlineData(599, true)]
    [InlineData(600, true)]
    [InlineData(601, false)]
    public void A_quote_is_accepted_only_between_the_minimum_and_maximum_length_inclusive(int length, bool accepted)
    {
        string text = new('a', length);

        _verifier.TryVerify(text, Chunk($"Intro. {text} Outro."), out _).ShouldBe(accepted);
    }
}
