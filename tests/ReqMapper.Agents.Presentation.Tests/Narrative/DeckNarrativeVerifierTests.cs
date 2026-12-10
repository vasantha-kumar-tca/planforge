using ReqMapper.Agents.Abstractions.Presentation;
using ReqMapper.Agents.Presentation.Narrative;
using ReqMapper.Agents.Presentation.Planning;
using ReqMapper.Agents.Presentation.Tests.TestData;

namespace ReqMapper.Agents.Presentation.Tests.Narrative;

public sealed class DeckNarrativeVerifierTests
{
    private readonly DeckRequest _request = new DeckRequestBuilder().Build();
    private readonly DeckOutline _outline;

    public DeckNarrativeVerifierTests() => _outline = DeckPlanner.Plan(_request);

    private string? Problem(DeckNarrative narrative) => DeckNarrativeVerifier.FindProblem(narrative, _request, _outline);

    [Fact]
    public void The_fixed_wording_is_always_acceptable()
    {
        Problem(FallbackNarrative.For(_request, _outline)).ShouldBeNull();
    }

    [Fact]
    public void A_summary_that_uses_only_numbers_of_the_request_is_accepted()
    {
        Problem(new DeckNarrative("The plan has 3 tasks and 16 hours of skill gap.", [])).ShouldBeNull();
    }

    [Fact]
    public void A_number_that_is_not_in_the_request_is_rejected()
    {
        Problem(new DeckNarrative("The plan has 977 tasks.", [])).ShouldNotBeNull();
    }

    [Fact]
    public void A_number_in_a_section_text_is_checked_too()
    {
        Problem(new DeckNarrative("Fine.", [new DeckSectionText(DeckSections.Timeline, "It takes 91 weeks.")])).ShouldNotBeNull();
    }

    [Fact]
    public void A_narrative_that_uses_the_figures_of_each_section_is_accepted()
    {
        DeckNarrative narrative = new(
            "Version 3 has 3 tasks, 24 hours estimated and 24 assigned.",
            [
                new DeckSectionText(DeckSections.Timeline, "The plan spans 6.5 weeks and has 16 skill gap hours."),
                new DeckSectionText(DeckSections.Utilisation, "Asha is at 75% and Ben at 50%, with 200 of 320 available hours assigned."),
                new DeckSectionText(DeckSections.RisksAndGaps, "1 skill gap and 1 risk need attention."),
            ]);

        Problem(narrative).ShouldBeNull();
    }

    [Theory]
    [InlineData("Asha is at 76% of capacity.")]
    [InlineData("Asha is at 12.5% of capacity.")]
    [InlineData("Utilisation is 7500% of capacity.")]
    public void A_percentage_that_is_not_on_the_utilisation_slide_is_rejected(string text)
    {
        Problem(new DeckNarrative("Fine.", [new DeckSectionText(DeckSections.Utilisation, text)])).ShouldNotBeNull();
    }

    [Theory]
    [InlineData("The plan spans 6.6 weeks.")]
    [InlineData("The plan spans 65 weeks.")]
    [InlineData("The plan spans 0.65 weeks.")]
    public void A_decimal_that_differs_from_the_figure_is_rejected(string text)
    {
        Problem(new DeckNarrative("Fine.", [new DeckSectionText(DeckSections.Timeline, text)])).ShouldNotBeNull();
    }

    [Fact]
    public void A_decimal_written_with_a_trailing_zero_is_the_same_figure()
    {
        Problem(new DeckNarrative("Fine.", [new DeckSectionText(DeckSections.Timeline, "The plan spans 6.50 weeks.")])).ShouldBeNull();
    }

    [Theory]
    [InlineData("1,200 hours are estimated.", true)]
    [InlineData("1 200 hours are estimated.", true)]
    [InlineData("1200 hours are estimated.", true)]
    [InlineData("1,300 hours are estimated.", false)]
    [InlineData("1 300 hours are estimated.", false)]
    public void Thousands_separators_do_not_hide_or_change_a_figure(string text, bool accepted)
    {
        DeckRequest request = new DeckRequestBuilder().Build();
        request = request with { Totals = request.Totals with { EstimatedHours = 1200m } };
        DeckOutline outline = DeckPlanner.Plan(request);

        string? problem = DeckNarrativeVerifier.FindProblem(new DeckNarrative("Fine.", [new DeckSectionText(DeckSections.Timeline, text)]), request, outline);

        (problem is null).ShouldBe(accepted);
    }

    [Theory]
    [InlineData("It takes twelve weeks.")]
    [InlineData("A dozen tasks are open.")]
    [InlineData("Half of the hours are assigned.")]
    [InlineData("The effort doubles, a double workload.")]
    [InlineData("Twenty-five hours remain.")]
    [InlineData("Hundreds of hours remain.")]
    public void A_number_spelled_out_in_words_is_rejected(string text)
    {
        Problem(new DeckNarrative("Fine.", [new DeckSectionText(DeckSections.Timeline, text)])).ShouldNotBeNull();
        Problem(new DeckNarrative(text, [])).ShouldNotBeNull();
    }

    [Fact]
    public void A_figure_that_is_on_another_section_is_rejected()
    {
        // 16 hours is the skill gap hours of the timeline; the utilisation slide shows no such figure.
        DeckNarrative swapped = new("Fine.", [new DeckSectionText(DeckSections.Utilisation, "The team has 16 hours of skill gap.")]);
        DeckNarrative inPlace = new("Fine.", [new DeckSectionText(DeckSections.Timeline, "The plan has 16 hours of skill gap.")]);

        Problem(swapped).ShouldNotBeNull();
        Problem(inPlace).ShouldBeNull();
    }

    [Fact]
    public void A_utilisation_percentage_is_not_allowed_in_the_timeline_text()
    {
        Problem(new DeckNarrative("Fine.", [new DeckSectionText(DeckSections.Timeline, "The budget is overrun by 75%.")])).ShouldNotBeNull();
    }

    [Fact]
    public void The_summary_may_use_only_its_own_figures()
    {
        Problem(new DeckNarrative("The plan has 24 hours estimated, 24 assigned and 16 in skill gap.", [])).ShouldBeNull();
        Problem(new DeckNarrative("The team is at 75% utilisation.", [])).ShouldNotBeNull();
        Problem(new DeckNarrative("The plan spans 6.5 weeks.", [])).ShouldNotBeNull();
    }

    [Fact]
    public void An_empty_summary_is_rejected()
    {
        Problem(new DeckNarrative("  ", [])).ShouldNotBeNull();
    }

    [Fact]
    public void A_summary_over_the_length_limit_is_rejected()
    {
        Problem(new DeckNarrative(new string('a', DeckLimits.SummaryMaxLength + 1), [])).ShouldNotBeNull();
    }

    [Fact]
    public void A_section_text_over_the_length_limit_is_rejected()
    {
        Problem(new DeckNarrative("Fine.", [new DeckSectionText(DeckSections.Timeline, new string('a', DeckLimits.SectionTextMaxLength + 1))])).ShouldNotBeNull();
    }

    [Fact]
    public void A_section_that_is_not_in_the_deck_is_rejected()
    {
        Problem(new DeckNarrative("Fine.", [new DeckSectionText("Budget", "Text.")])).ShouldNotBeNull();
    }

    [Fact]
    public void The_same_section_twice_is_rejected()
    {
        DeckSectionText text = new(DeckSections.Timeline, "Text.");

        Problem(new DeckNarrative("Fine.", [text, text])).ShouldNotBeNull();
    }

    [Fact]
    public void The_reason_does_not_repeat_the_rejected_text()
    {
        string? reason = Problem(new DeckNarrative("The plan has 977 tasks.", []));

        reason.ShouldNotBeNull().ShouldNotContain("977");
    }
}
