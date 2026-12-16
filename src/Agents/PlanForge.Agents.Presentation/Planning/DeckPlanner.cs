using PlanForge.Agents.Abstractions.Presentation;

namespace PlanForge.Agents.Presentation.Planning;

/// <summary>
/// Decides the slides of a deck: which sections the tone has, how tables and charts split into pages, what is left out and what is
/// cut at the slide cap (ADR 0051, ADR 0056). Pure C#: the same request always gives the same outline, and no figure is computed
/// here, only copied, sorted and formatted.
/// </summary>
internal static class DeckPlanner
{
    private const string ExecutiveLabel = "Executive plan";
    private const string TechnicalLabel = "Technical plan";

    public static DeckOutline Plan(DeckRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        bool executive = request.Tone == DeckTone.Executive;
        List<DeckSection> sections = executive ? ExecutiveSections(request) : TechnicalSections(request);
        FitToCap(sections, executive ? DeckLimits.ExecutiveSlideCap : DeckLimits.TechnicalSlideCap);

        return new DeckOutline([.. sections.SelectMany(section => section.Finish())]);
    }

    // The cap counts every slide. It is met by removing one page at a time from the section with the most pages; on a tie, from the
    // later section. A section of one page (cover, divider, summary, none-found) is never touched.
    private static void FitToCap(List<DeckSection> sections, int cap)
    {
        while (sections.Sum(section => section.PageCount) > cap)
        {
            DeckSection longest = sections.Where(section => section.PageCount > 1).OrderByDescending(section => section.PageCount).ThenByDescending(section => sections.IndexOf(section)).First();
            longest.DropLastPage();
        }
    }

    private static List<DeckSection> ExecutiveSections(DeckRequest request)
    {
        List<DeckSection> sections =
        [
            Fixed(FigureSlides.Cover(request, ExecutiveLabel)),
            Fixed(FigureSlides.Summary(request, "Executive summary")),
        ];

        AddIfAny(sections, Section(DeckSections.Stack, "technology", "technologies", TableSections.StackAtAGlance(request.Stack)));
        sections.Add(new DeckSection(DeckSections.Timeline, "figure", "figures", [FigureSlides.Timeline(request)]));
        AddIfAny(sections, Section(DeckSections.Utilisation, "team member", "team members", ChartSlides.Utilisation(request, executive: true)));
        sections.Add(ExecutiveRisksAndGaps(request));
        AddIfAny(sections, Decisions(request.SkillGaps));

        return sections;
    }

    private static DeckSection ExecutiveRisksAndGaps(DeckRequest request)
    {
        bool hasGaps = request.SkillGaps.Count > 0;
        DeckSlide gaps = hasGaps ? ChartSlides.SkillGaps(request, executive: true) : FigureSlides.NoSkillGaps("Skill gaps");
        IReadOnlyList<DeckSlide> risks = TableSections.Risks([.. request.Risks.Take(DeckLimits.ExecutiveRiskRows)], TableStyle.Executive, "Top risks", narrativeOnFirstPage: !hasGaps);
        int hidden = request.Risks.Count - DeckLimits.ExecutiveRiskRows;
        DeckSlide risksSlide = risks.Count == 0
            ? FigureSlides.NoRisks("Top risks")
            : risks[0] with { MoreLine = hidden > 0 ? DeckSection.MoreLine(hidden, "risk", "risks") : null };

        return new DeckSection(DeckSections.RisksAndGaps, "gap or risk", "gaps and risks", [gaps, risksSlide], hasNarrative: hasGaps || risks.Count > 0);
    }

    private static DeckSection? Decisions(IReadOnlyList<DeckSkillGap> gaps)
    {
        string[] decisions = [.. gaps.Where(gap => !string.IsNullOrWhiteSpace(gap.Recommendation)).Select(gap => $"{gap.SkillName}: {gap.Recommendation}")];
        if (decisions.Length == 0)
        {
            return null;
        }

        DeckSlide slide = FigureSlides.List("Decisions needed", [.. decisions.Take(DeckLimits.ExecutiveDecisionLines)]);
        int hidden = decisions.Length - DeckLimits.ExecutiveDecisionLines;

        return new DeckSection(DeckSections.Decisions, "decision", "decisions", [hidden > 0 ? slide with { MoreLine = DeckSection.MoreLine(hidden, "decision", "decisions") } : slide]);
    }

    private static List<DeckSection> TechnicalSections(DeckRequest request)
    {
        List<DeckSection> sections = [Fixed(FigureSlides.Cover(request, TechnicalLabel)), Fixed(FigureSlides.Summary(request, "Plan summary"))];
        int dividers = 0;

        DeckSection? blueprint = Section(DeckSections.Blueprint, "technology choice", "technology choices", TableSections.Blueprint(request.Stack));
        AddGroup(sections, ref dividers, "Technology blueprint", DeckFormat.Count(request.Stack.Count, "technology choice", "technology choices"), [blueprint]);

        DeckSection? breakdown = Section(DeckSections.Breakdown, "task", "tasks", TableSections.Breakdown(request.Epics));
        DeckSection? assignments = Section(DeckSections.Assignments, "assignment", "assignments", TableSections.Assignments(request));
        AddGroup(sections, ref dividers, "Delivery plan", $"{DeckFormat.Count(request.Totals.EpicCount, "epic", "epics")} · {DeckFormat.Count(request.Totals.TaskCount, "task", "tasks")}", [breakdown, assignments]);

        DeckSection? utilisation = Section(DeckSections.Utilisation, "team member", "team members", ChartSlides.Utilisation(request, executive: false));
        AddGroup(
            sections,
            ref dividers,
            "Team and capacity",
            $"{DeckFormat.Count(request.Members.Count, "team member", "team members")} · {DeckFormat.Count(request.SkillGaps.Count, "skill gap", "skill gaps")}",
            [utilisation, TechnicalSkillGaps(request)]);

        AddGroup(sections, ref dividers, "Risks and assumptions", DeckFormat.Count(request.Risks.Count, "risk", "risks"), [TechnicalRisks(request), new DeckSection(DeckSections.Assumptions, "assumption", "assumptions", [FigureSlides.Assumptions(request)])]);

        return sections;
    }

    private static DeckSection TechnicalSkillGaps(DeckRequest request)
    {
        if (request.SkillGaps.Count == 0)
        {
            return new DeckSection(DeckSections.SkillGaps, "skill gap", "skill gaps", [FigureSlides.NoSkillGaps("Skill gaps")], hasNarrative: false);
        }

        return new DeckSection(DeckSections.SkillGaps, "skill gap", "skill gaps", [ChartSlides.SkillGaps(request, executive: false), .. TableSections.SkillGapDetails(request.SkillGaps)]);
    }

    private static DeckSection TechnicalRisks(DeckRequest request)
    {
        IReadOnlyList<DeckSlide> pages = TableSections.Risks(request.Risks, TableStyle.Technical, "Risks", narrativeOnFirstPage: true);

        return pages.Count == 0
            ? new DeckSection(DeckSections.Risks, "risk", "risks", [FigureSlides.NoRisks("Risks")], hasNarrative: false)
            : new DeckSection(DeckSections.Risks, "risk", "risks", pages);
    }

    // A divider and its sections; a group whose sections are all empty has no divider either.
    private static void AddGroup(List<DeckSection> sections, ref int dividers, string title, string teaser, IEnumerable<DeckSection?> members)
    {
        DeckSection[] present = [.. members.OfType<DeckSection>()];
        if (present.Length == 0)
        {
            return;
        }

        dividers++;
        sections.Add(Fixed(FigureSlides.Divider(dividers, title, teaser, [.. present.Select(section => section.Label)])));
        sections.AddRange(present);
    }

    private static DeckSection Fixed(DeckSlide slide) => new(slide.Kind.ToString(), "slide", "slides", [slide], hasNarrative: false);

    private static DeckSection? Section(string name, string singular, string plural, IReadOnlyList<DeckSlide> pages) =>
        pages.Count == 0 ? null : new DeckSection(name, singular, plural, pages);

    private static void AddIfAny(List<DeckSection> sections, DeckSection? section)
    {
        if (section is not null)
        {
            sections.Add(section);
        }
    }
}
