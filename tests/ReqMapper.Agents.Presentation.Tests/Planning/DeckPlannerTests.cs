using ReqMapper.Agents.Abstractions.Presentation;
using ReqMapper.Agents.Presentation.Planning;
using ReqMapper.Agents.Presentation.Tests.TestData;

namespace ReqMapper.Agents.Presentation.Tests.Planning;

public sealed class DeckPlannerTests
{
    private static string[] Titles(DeckOutline outline) => [.. outline.Slides.Select(slide => slide.Title)];

    [Fact]
    public void An_executive_deck_has_the_executive_slides_in_order()
    {
        DeckOutline outline = DeckPlanner.Plan(new DeckRequestBuilder().Build());

        Titles(outline).ShouldBe(
        [
            "Harbourview",
            "Executive summary",
            "Technology stack at a glance",
            "Timeline and effort",
            "Team utilisation",
            "Top risks and skill gaps",
            "Decisions needed",
        ]);
        outline.Sections.ShouldBe([DeckSections.Stack, DeckSections.Timeline, DeckSections.Utilisation, DeckSections.RisksAndGaps, DeckSections.Decisions]);
    }

    [Fact]
    public void An_executive_deck_omits_the_sections_that_have_nothing_to_say()
    {
        DeckOutline outline = DeckPlanner.Plan(new DeckRequestBuilder().WithStack().WithoutGapsAndRisks().Build());

        Titles(outline).ShouldNotContain("Technology stack at a glance");
        Titles(outline).ShouldNotContain("Top risks and skill gaps");
        Titles(outline).ShouldNotContain("Decisions needed");
        outline.Slides.Count.ShouldBe(4);
    }

    [Fact]
    public void A_technical_deck_has_the_technical_slides_in_order()
    {
        DeckOutline outline = DeckPlanner.Plan(new DeckRequestBuilder().Technical().Build());

        outline.Slides[0].Kind.ShouldBe(SlideKind.Title);
        outline.Slides[0].ShowsSummary.ShouldBeTrue();
        outline.Sections.ShouldBe(
        [
            DeckSections.Blueprint,
            DeckSections.Breakdown,
            DeckSections.Assignments,
            DeckSections.Utilisation,
            DeckSections.SkillGaps,
            DeckSections.Risks,
            DeckSections.Assumptions,
        ]);
    }

    [Theory]
    [InlineData(10, 1)]
    [InlineData(11, 2)]
    public void Tasks_split_over_slides_at_ten_rows(int taskCount, int expectedPages)
    {
        DeckRequest request = new DeckRequestBuilder().Technical().WithEpics(DeckRequestBuilder.Epic("Portal", taskCount)).Build();

        DeckOutline outline = DeckPlanner.Plan(request);

        outline.Slides.Count(slide => slide.Title.StartsWith("Epic and task breakdown", StringComparison.Ordinal)).ShouldBe(expectedPages);
        outline.Slides.Where(slide => slide.Title.StartsWith("Epic and task breakdown", StringComparison.Ordinal)).Sum(slide => slide.RowCount).ShouldBe(taskCount);
    }

    [Fact]
    public void An_executive_deck_over_the_cap_loses_pages_from_the_largest_section_and_the_later_one_on_a_tie()
    {
        DeckStackChoice[] stack = [.. Enumerable.Range(1, 40).Select(index => DeckRequestBuilder.Choice("Layer", $"Tool {index}", "Mandated"))];
        DeckRequest request = new DeckRequestBuilder().WithStack(stack).WithMembers(40).Build();

        DeckOutline outline = DeckPlanner.Plan(request);

        // 14 slides planned: stack 5 pages, utilisation 4 pages. The stack loses one (largest), then the tie goes to utilisation.
        outline.Slides.Count.ShouldBe(DeckLimits.ExecutiveSlideCap);
        DeckSlide[] stackSlides = [.. outline.Slides.Where(slide => slide.Title.StartsWith("Technology stack at a glance", StringComparison.Ordinal))];
        DeckSlide[] memberSlides = [.. outline.Slides.Where(slide => slide.Title.StartsWith("Team utilisation", StringComparison.Ordinal))];
        stackSlides.Length.ShouldBe(4);
        memberSlides.Length.ShouldBe(3);
        stackSlides[^1].MoreLine.ShouldNotBeNull().ShouldStartWith("8 more technologies");
        memberSlides[^1].MoreLine.ShouldNotBeNull().ShouldStartWith("4 more team members");
        memberSlides[^1].Title.ShouldBe("Team utilisation (3 of 3)");
        outline.Slides.Where(slide => slide.MoreLine is not null).Count().ShouldBe(2);
    }

    [Fact]
    public void An_executive_deck_just_under_the_cap_is_not_cut()
    {
        DeckStackChoice[] stack = [.. Enumerable.Range(1, 30).Select(index => DeckRequestBuilder.Choice("Layer", $"Tool {index}", "Mandated"))];

        DeckOutline outline = DeckPlanner.Plan(new DeckRequestBuilder().WithStack(stack).WithMembers(24).Build());

        outline.Slides.Count.ShouldBe(11);
        outline.Slides.ShouldAllBe(slide => slide.MoreLine == null);
    }

    [Fact]
    public void A_long_technical_deck_is_cut_to_forty_slides_with_the_number_of_hidden_rows()
    {
        DeckRequest request = new DeckRequestBuilder().Technical().WithEpics(DeckRequestBuilder.Epic("Portal", 400)).WithMembers(30).Build();

        DeckOutline outline = DeckPlanner.Plan(request);

        // 48 slides planned; the 40-page breakdown is the largest and loses 8 pages of 10 tasks.
        outline.Slides.Count.ShouldBe(DeckLimits.TechnicalSlideCap);
        DeckSlide[] breakdown = [.. outline.Slides.Where(slide => slide.Title.StartsWith("Epic and task breakdown", StringComparison.Ordinal))];
        breakdown.Length.ShouldBe(32);
        breakdown.Sum(slide => slide.RowCount).ShouldBe(320);
        breakdown[^1].MoreLine.ShouldNotBeNull().ShouldStartWith("80 more tasks");
    }

    [Fact]
    public void Page_numbers_count_the_pages_that_are_left_after_the_cap()
    {
        DeckRequest request = new DeckRequestBuilder().Technical().WithEpics(DeckRequestBuilder.Epic("Portal", 300)).Build();

        DeckOutline outline = DeckPlanner.Plan(request);

        DeckSlide[] assignments = [.. outline.Slides.Where(slide => slide.Title.StartsWith("Assignments: Asha", StringComparison.Ordinal))];
        assignments.Length.ShouldBeGreaterThan(1);
        assignments.Select(slide => slide.Title).ShouldBe([.. Enumerable.Range(1, assignments.Length).Select(page => $"Assignments: Asha ({page} of {assignments.Length})")]);
    }

    [Fact]
    public void Every_section_keeps_at_least_one_slide_however_small_the_cap_makes_the_room()
    {
        DeckRequest request = new DeckRequestBuilder().Technical().WithEpics(DeckRequestBuilder.Epic("Portal", 500)).WithMembers(200).WithGaps(300).WithRisks(300).Build();

        DeckOutline outline = DeckPlanner.Plan(request);

        outline.Slides.Count.ShouldBeLessThanOrEqualTo(DeckLimits.TechnicalSlideCap);
        outline.Sections.ShouldContain(DeckSections.Assumptions);
        outline.Sections.ShouldContain(DeckSections.SkillGaps);
    }

    [Fact]
    public void Planning_the_same_request_twice_gives_the_same_titles()
    {
        DeckRequest request = new DeckRequestBuilder().Technical().Build();

        Titles(DeckPlanner.Plan(request)).ShouldBe(Titles(DeckPlanner.Plan(request)));
    }
}
