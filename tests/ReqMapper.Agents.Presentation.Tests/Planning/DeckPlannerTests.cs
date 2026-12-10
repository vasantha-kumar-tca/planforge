using ReqMapper.Agents.Abstractions.Presentation;
using ReqMapper.Agents.Presentation.Fitting;
using ReqMapper.Agents.Presentation.Planning;
using ReqMapper.Agents.Presentation.Rendering;
using ReqMapper.Agents.Presentation.Tests.TestData;

namespace ReqMapper.Agents.Presentation.Tests.Planning;

public sealed class DeckPlannerTests
{
    private const string Breakdown = "Epic and task breakdown";

    private static string[] Titles(DeckOutline outline) => [.. outline.Slides.Select(slide => slide.Title)];

    private static DeckSlide[] Pages(DeckOutline outline, string titlePrefix) =>
        [.. outline.Slides.Where(slide => slide.Title.StartsWith(titlePrefix, StringComparison.Ordinal))];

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
            "Skill gaps",
            "Top risks",
            "Decisions needed",
        ]);
        outline.Sections.ShouldBe([DeckSections.Stack, DeckSections.Timeline, DeckSections.Utilisation, DeckSections.RisksAndGaps, DeckSections.Decisions]);
    }

    [Fact]
    public void An_executive_deck_without_a_stack_or_decisions_omits_those_slides_and_says_none_found_for_gaps_and_risks()
    {
        DeckOutline outline = DeckPlanner.Plan(new DeckRequestBuilder().WithStack().WithoutGapsAndRisks().Build());

        Titles(outline).ShouldNotContain("Technology stack at a glance");
        Titles(outline).ShouldNotContain("Decisions needed");
        outline.Slides.Count.ShouldBe(6);
        DeckSlide[] none = [.. outline.Slides.Where(slide => slide.Kind == SlideKind.NoneFound)];
        none.Select(slide => slide.NoneFoundHeading).ShouldBe(["No skill gaps found", "No risks found"]);
        none.ShouldAllBe(slide => slide.Section == null);
    }

    [Fact]
    public void A_technical_deck_has_a_cover_a_summary_and_four_dividers_before_its_sections()
    {
        DeckOutline outline = DeckPlanner.Plan(new DeckRequestBuilder().Technical().Build());

        outline.Slides[0].Kind.ShouldBe(SlideKind.Cover);
        outline.Slides[1].ShowsSummary.ShouldBeTrue();
        outline.Slides.Where(slide => slide.Kind == SlideKind.Divider).Select(slide => slide.Number).ShouldBe(["01", "02", "03", "04"]);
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

    [Fact]
    public void An_executive_deck_has_no_dividers()
    {
        DeckOutline outline = DeckPlanner.Plan(new DeckRequestBuilder().WithMembers(20).Build());

        outline.Slides.ShouldNotContain(slide => slide.Kind == SlideKind.Divider);
    }

    [Fact]
    public void A_divider_lists_the_slides_of_its_group()
    {
        DeckOutline outline = DeckPlanner.Plan(new DeckRequestBuilder().Technical().Build());

        DeckSlide delivery = outline.Slides.Single(slide => slide.Kind == SlideKind.Divider && slide.Title == "Delivery plan");

        delivery.Lines.ShouldBe([Breakdown, "Assignments by team member"]);
        delivery.Teaser.ShouldBe("1 epic · 3 tasks");
    }

    [Fact]
    public void A_count_of_one_is_written_in_the_singular()
    {
        DeckOutline outline = DeckPlanner.Plan(new DeckRequestBuilder().Technical().WithEpics(DeckRequestBuilder.Epic("Portal", 1)).Build());

        outline.Slides.Single(slide => slide.Title == "Delivery plan").Teaser.ShouldBe("1 epic · 1 task");
    }

    [Fact]
    public void A_technical_deck_without_gaps_or_risks_says_none_found_and_keeps_its_sections_honest()
    {
        DeckOutline outline = DeckPlanner.Plan(new DeckRequestBuilder().Technical().WithoutGapsAndRisks().Build());

        outline.Slides.Count(slide => slide.Kind == SlideKind.NoneFound).ShouldBe(2);
        outline.Sections.ShouldNotContain(DeckSections.SkillGaps);
        outline.Sections.ShouldNotContain(DeckSections.Risks);
    }

    [Fact]
    public void Tasks_split_over_slides_by_height_and_no_table_runs_past_the_footer()
    {
        DeckRequest request = new DeckRequestBuilder().Technical().WithEpics(DeckRequestBuilder.Epic("Portal", 60)).Build();

        DeckOutline outline = DeckPlanner.Plan(request);

        DeckSlide[] pages = Pages(outline, Breakdown);
        pages.Length.ShouldBeGreaterThan(1);
        pages.Sum(slide => slide.RowCount).ShouldBe(60);
        foreach (DeckSlide page in pages)
        {
            double top = DeckTheme.ContentTop + (page.Section is null ? 0 : DeckTheme.NarrativeReserve);
            (top + page.Table!.Layout().TotalHeight).ShouldBeLessThanOrEqualTo(DeckTheme.ContentBottom);
        }
    }

    [Fact]
    public void Every_table_of_the_longest_plan_ends_above_the_footer_in_both_tones()
    {
        foreach (DeckTone tone in new[] { DeckTone.Executive, DeckTone.Technical })
        {
            DeckOutline outline = DeckPlanner.Plan(DeckRequestBuilder.Northmere(tone));

            foreach (DeckSlide slide in outline.Slides.Where(slide => slide.Table is not null))
            {
                double top = DeckTheme.ContentTop + (slide.Section is null ? 0 : DeckTheme.NarrativeReserve);
                (top + slide.Table!.Layout().TotalHeight).ShouldBeLessThanOrEqualTo(DeckTheme.ContentBottom, $"{tone}: {slide.Title}");
            }
        }
    }

    [Fact]
    public void Table_cells_never_run_past_their_line_cap()
    {
        DeckOutline outline = DeckPlanner.Plan(DeckRequestBuilder.Northmere(DeckTone.Technical));

        foreach (DeckSlide slide in outline.Slides.Where(slide => slide.Table is not null))
        {
            DeckTable table = slide.Table!;
            for (int column = 0; column < table.Columns.Count; column++)
            {
                double width = table.ColumnWidths[column] - (2 * TableFit.InsetX);
                foreach (IReadOnlyList<DeckCell> row in table.Rows)
                {
                    TextMeasure.LineCount(row[column].Text, table.FontSize, bold: false, width).ShouldBeLessThanOrEqualTo(DeckLimits.TechnicalCellLines);
                }
            }
        }
    }

    [Fact]
    public void An_executive_deck_over_the_cap_loses_pages_from_the_largest_section()
    {
        DeckStackChoice[] stack = [.. Enumerable.Range(1, 120).Select(index => DeckRequestBuilder.Choice("Layer", $"Tool {index}", "Mandated"))];
        DeckRequest request = new DeckRequestBuilder().WithStack(stack).Build();

        DeckOutline outline = DeckPlanner.Plan(request);

        outline.Slides.Count.ShouldBe(DeckLimits.ExecutiveSlideCap);
        DeckSlide[] stackSlides = Pages(outline, "Technology stack at a glance");
        stackSlides[^1].MoreLine.ShouldNotBeNull().ShouldContain("more technologies");
        outline.Slides.Count(slide => slide.MoreLine is not null).ShouldBe(1);
    }

    [Fact]
    public void An_executive_deck_that_fits_is_not_cut()
    {
        DeckOutline outline = DeckPlanner.Plan(new DeckRequestBuilder().Build());

        outline.Slides.Count.ShouldBeLessThanOrEqualTo(DeckLimits.ExecutiveSlideCap);
        outline.Slides.ShouldAllBe(slide => slide.MoreLine == null);
    }

    [Fact]
    public void The_executive_utilisation_chart_shows_the_busiest_members_and_says_how_many_are_left_out()
    {
        DeckOutline outline = DeckPlanner.Plan(new DeckRequestBuilder().WithMembers(20).Build());

        DeckSlide chart = outline.Slides.Single(slide => slide.Title == "Team utilisation");

        chart.Chart!.Bars.Count.ShouldBe(DeckLimits.UtilisationBarsPerChart);
        chart.MoreLine.ShouldNotBeNull().ShouldStartWith("8 more team members");
    }

    [Fact]
    public void An_over_ceiling_member_is_marked_in_the_chart_label_and_the_side_panel()
    {
        DeckRequest request = new DeckRequestBuilder().Members(new DeckMember("Asha", 160m, 150m, 93.8m), new DeckMember("Ben", 160m, 80m, 50m)).Build();

        DeckChart chart = DeckPlanner.Plan(request).Slides.Single(slide => slide.Title == "Team utilisation").Chart!;

        chart.Bars.Select(bar => (bar.Category, bar.OverCeiling)).ShouldBe([("Asha (over)", true), ("Ben", false)]);
        chart.SideLines.ShouldBe(["Asha: 94%"]);
        chart.Ceiling.ShouldBe(0.8m);
    }

    [Theory]
    [InlineData(80.4, false)]
    [InlineData(80.5, true)]
    [InlineData(79.6, false)]
    public void A_member_is_over_the_ceiling_when_the_whole_percent_shown_is_above_it(double percent, bool over)
    {
        DeckRequest request = new DeckRequestBuilder().Members(new DeckMember("Asha", 160m, 130m, (decimal)percent)).Build();

        DeckChart chart = DeckPlanner.Plan(request).Slides.Single(slide => slide.Title == "Team utilisation").Chart!;

        chart.Bars.Single().OverCeiling.ShouldBe(over);
        chart.Bars.Single().Category.EndsWith("(over)", StringComparison.Ordinal).ShouldBe(over);
        chart.SideLines.ShouldBe(over ? [$"Asha: {Math.Round(percent, MidpointRounding.AwayFromZero)}%"] : ["Nobody is over the ceiling."]);
    }

    [Fact]
    public void Side_lines_that_do_not_fit_the_panel_are_dropped_with_a_count_of_the_rest()
    {
        DeckSkillGap[] gaps = [.. Enumerable.Range(1, 3).Select(index => new DeckSkillGap($"Skill {index}", 1, 8m, string.Join(' ', Enumerable.Repeat("word", 80))))];
        DeckRequest request = new DeckRequestBuilder().Gaps(gaps).Build();

        DeckChart chart = DeckPlanner.Plan(request).Slides.Single(slide => slide.Title == "Skill gaps").Chart!;

        chart.SideLines[^1].ShouldBe("and 1 more");
        ChartPanelLayout.ContentHeight(chart.Side, chart.SideHeading, chart.SideLines).ShouldBeLessThanOrEqualTo(ChartPanelLayout.AvailableHeight(hasMoreLine: false));
    }

    [Theory]
    [InlineData(DeckTone.Executive)]
    [InlineData(DeckTone.Technical)]
    public void The_side_panel_content_of_every_chart_fits_the_panel_in_both_fixtures(DeckTone tone)
    {
        foreach (DeckRequest request in new[] { DeckRequestBuilder.Northmere(tone), DeckRequestBuilder.TalentPool(tone) })
        {
            foreach (DeckSlide slide in DeckPlanner.Plan(request).Slides.Where(slide => slide.Chart is not null))
            {
                DeckChart chart = slide.Chart!;
                ChartPanelLayout.ContentHeight(chart.Side, chart.SideHeading, chart.SideLines).ShouldBeLessThanOrEqualTo(ChartPanelLayout.AvailableHeight(slide.MoreLine is not null));
            }
        }
    }

    [Fact]
    public void The_northmere_totals_are_worked_out_from_its_data()
    {
        DeckRequest request = DeckRequestBuilder.Northmere(DeckTone.Executive);

        request.Totals.SkillGapHours.ShouldBe(request.SkillGaps.Sum(gap => gap.Hours));
        request.Totals.SkillGapHours.ShouldBe(192m);
        request.Totals.SkillGapTaskCount.ShouldBe(request.SkillGaps.Sum(gap => gap.TaskCount));
        request.Totals.AssignedHours.ShouldBe(request.Epics.SelectMany(epic => epic.Tasks).Sum(task => task.Assignments.Sum(assignment => assignment.Hours)));
        (request.Totals.AssignedHours + request.Totals.UnassignedHours).ShouldBe(request.Totals.EstimatedHours);
    }

    [Fact]
    public void A_text_past_its_line_cap_ends_in_an_ellipsis_in_the_technical_northmere_deck()
    {
        DeckOutline outline = DeckPlanner.Plan(DeckRequestBuilder.Northmere(DeckTone.Technical));

        outline.Slides.Where(slide => slide.Table is not null).SelectMany(slide => slide.Table!.Rows).SelectMany(row => row).ShouldContain(cell => cell.Text.EndsWith('…'));
    }

    [Fact]
    public void A_divider_does_not_list_a_single_section_that_has_its_own_name()
    {
        DeckOutline outline = DeckPlanner.Plan(new DeckRequestBuilder().Technical().Build());

        DeckSlide blueprint = outline.Slides.Single(slide => slide.Kind == SlideKind.Divider && slide.Title == "Technology blueprint");
        DeckSlide delivery = outline.Slides.Single(slide => slide.Kind == SlideKind.Divider && slide.Title == "Delivery plan");

        blueprint.Lines.ShouldBeEmpty();
        delivery.Lines.ShouldNotBeEmpty();
    }

    [Fact]
    public void A_member_without_available_hours_has_no_bar_and_is_named_in_the_side_panel()
    {
        DeckRequest request = new DeckRequestBuilder().Members(new DeckMember("Asha", 160m, 80m, 50m), new DeckMember("Zoe", 0m, 0m, null)).Build();

        DeckChart chart = DeckPlanner.Plan(request).Slides.Single(slide => slide.Title == "Team utilisation").Chart!;

        chart.Bars.Count.ShouldBe(1);
        chart.SideLines.ShouldContain("No available hours: Zoe");
    }

    [Fact]
    public void The_skill_gap_chart_measures_hours_and_the_side_panel_counts_tasks()
    {
        DeckRequest request = new DeckRequestBuilder().Technical().Gaps(new DeckSkillGap("Go", 2, 16m, "Hire."), new DeckSkillGap("Rust", 1, 40m, "Train.")).Build();

        DeckSlide slide = DeckPlanner.Plan(request).Slides.Single(candidate => candidate.Chart?.Kind == ChartKind.SkillGaps);

        slide.Chart!.Bars.Select(bar => (bar.Category, bar.Value)).ShouldBe([("Rust", 40m), ("Go", 16m)]);
        slide.Chart.Side.Select(figure => figure.Label).ShouldBe(["Skill gap hours", "Tasks affected"]);
    }

    [Fact]
    public void A_long_technical_deck_is_cut_to_forty_slides_with_the_number_of_hidden_rows()
    {
        DeckRequest request = new DeckRequestBuilder().Technical().WithEpics(DeckRequestBuilder.Epic("Portal", 800)).WithMembers(30).Build();

        DeckOutline outline = DeckPlanner.Plan(request);

        outline.Slides.Count.ShouldBe(DeckLimits.TechnicalSlideCap);
        DeckSlide[] breakdown = Pages(outline, Breakdown);
        breakdown[^1].MoreLine.ShouldNotBeNull().ShouldContain("more tasks");
    }

    [Fact]
    public void Page_numbers_count_the_pages_that_are_left_after_the_cap()
    {
        DeckRequest request = new DeckRequestBuilder().Technical().WithEpics(DeckRequestBuilder.Epic("Portal", 300)).Build();

        DeckOutline outline = DeckPlanner.Plan(request);

        DeckSlide[] assignments = Pages(outline, "Assignments by team member");
        assignments.Length.ShouldBeGreaterThan(1);
        assignments.Select(slide => slide.Title).ShouldBe([.. Enumerable.Range(1, assignments.Length).Select(page => $"Assignments by team member ({page} of {assignments.Length})")]);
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

    [Theory]
    [InlineData(DeckTone.Executive, DeckLimits.ExecutiveSlideCap)]
    [InlineData(DeckTone.Technical, DeckLimits.TechnicalSlideCap)]
    public void The_longest_plan_stays_within_the_slide_cap(DeckTone tone, int cap)
    {
        DeckOutline outline = DeckPlanner.Plan(DeckRequestBuilder.Northmere(tone));

        outline.Slides.Count.ShouldBeLessThanOrEqualTo(cap);
    }

    [Fact]
    public void Planning_the_same_request_twice_gives_the_same_titles()
    {
        DeckRequest request = new DeckRequestBuilder().Technical().Build();

        Titles(DeckPlanner.Plan(request)).ShouldBe(Titles(DeckPlanner.Plan(request)));
    }
}
