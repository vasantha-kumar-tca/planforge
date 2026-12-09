using ReqMapper.Agents.Abstractions.Presentation;

namespace ReqMapper.Agents.Presentation.Planning;

/// <summary>
/// Decides the slides of a deck: which sections the tone has, how tables split into pages, what is left out and what is cut
/// at the slide cap (ADR 0051). Pure C#: the same request always gives the same outline, and no figure is computed here,
/// only copied and formatted.
/// </summary>
internal static class DeckPlanner
{
    public static DeckOutline Plan(DeckRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        bool executive = request.Tone == DeckTone.Executive;
        List<DeckSection> sections = executive ? ExecutiveSections(request) : TechnicalSections(request);
        FitToCap(sections, executive ? DeckLimits.ExecutiveSlideCap : DeckLimits.TechnicalSlideCap);

        return new DeckOutline([.. sections.SelectMany(section => section.Finish())]);
    }

    // The cap is met by removing one page at a time from the section with the most pages; on a tie, from the later section.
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
            TitleSection(request, "Executive plan", showsSummary: false),
            new DeckSection("Summary", "figures", [new DeckSlide(SlideKind.Content, "Executive summary") { ShowsSummary = true, Figures = SummaryFigures(request.Totals) }], hasNarrative: false),
        ];

        AddIfAny(sections, StackAtAGlance(request.Stack));
        sections.Add(Single(DeckSections.Timeline, "figures", new DeckSlide(SlideKind.Content, "Timeline and effort") { Figures = TimelineFigures(request) }));
        sections.Add(Utilisation(request.Members));
        AddIfAny(sections, TopRisksAndGaps(request));
        AddIfAny(sections, Decisions(request.SkillGaps));

        return sections;
    }

    private static List<DeckSection> TechnicalSections(DeckRequest request)
    {
        List<DeckSection> sections = [TitleSection(request, "Technical plan", showsSummary: true)];

        AddIfAny(sections, Blueprint(request.Stack));
        sections.Add(Breakdown(request.Epics));
        AddIfAny(sections, Assignments(request));
        sections.Add(Utilisation(request.Members));
        AddIfAny(sections, SkillGaps(request.SkillGaps));
        AddIfAny(sections, Risks(request.Risks));
        sections.Add(Single(DeckSections.Assumptions, "assumptions", new DeckSlide(SlideKind.Content, "Assumptions") { Lines = AssumptionLines(request) }));

        return sections;
    }

    private static void AddIfAny(List<DeckSection> sections, DeckSection? section)
    {
        if (section is not null)
        {
            sections.Add(section);
        }
    }

    private static DeckSection TitleSection(DeckRequest request, string kind, bool showsSummary) =>
        new("Title", "slides", [new DeckSlide(SlideKind.Title, request.ProjectName)
        {
            Subtitle = $"{kind} · Version {DeckFormat.Count(request.VersionNumber)} · {DeckFormat.Date(request.VersionCreatedAt)}",
            ShowsSummary = showsSummary,
        }], hasNarrative: false);

    private static DeckSection Single(string name, string rowNoun, DeckSlide slide) => new(name, rowNoun, [slide]);

    private static List<DeckFigure> SummaryFigures(DeckTotals totals) =>
    [
        new("Tasks", DeckFormat.Count(totals.TaskCount)),
        new("Estimated hours", DeckFormat.Hours(totals.EstimatedHours)),
        new("Assigned hours", DeckFormat.Hours(totals.AssignedHours)),
        new("Skill gap hours", DeckFormat.Hours(totals.SkillGapHours)),
    ];

    private static List<DeckFigure> TimelineFigures(DeckRequest request) =>
    [
        new("Project weeks", DeckFormat.Number(request.ProjectWeeks)),
        new("Estimated hours", DeckFormat.Hours(request.Totals.EstimatedHours)),
        new("Assigned hours", DeckFormat.Hours(request.Totals.AssignedHours)),
        new("Unassigned hours", DeckFormat.Hours(request.Totals.UnassignedHours)),
        new("Skill gap hours", DeckFormat.Hours(request.Totals.SkillGapHours)),
    ];

    private static DeckSection? StackAtAGlance(IReadOnlyList<DeckStackChoice> stack)
    {
        if (stack.Count == 0)
        {
            return null;
        }

        string[] mandated = [.. stack.Where(StackOrigin.IsMandated).Select(StackLabel)];
        string[] proposed = [.. stack.Where(choice => !StackOrigin.IsMandated(choice)).Select(StackLabel)];
        int rowCount = Math.Max(mandated.Length, proposed.Length);
        List<IReadOnlyList<string>> rows = [.. Enumerable.Range(0, rowCount).Select(index => (IReadOnlyList<string>)[CellAt(mandated, index), CellAt(proposed, index)])];

        return new DeckSection(
            DeckSections.Stack,
            "technologies",
            Paged(rows, DeckLimits.ExecutiveStackRowsPerSlide, ["Mandated", "Proposed"], "Technology stack at a glance"));
    }

    private static string StackLabel(DeckStackChoice choice) =>
        $"{choice.Layer}: {choice.Technology}" + (choice.PotentialGap ? " (Potential gap)" : string.Empty);

    private static string CellAt(string[] cells, int index) => index < cells.Length ? cells[index] : string.Empty;

    private static DeckSection Utilisation(IReadOnlyList<DeckMember> members)
    {
        List<IReadOnlyList<string>> rows =
        [
            .. members.Select(member => (IReadOnlyList<string>)
            [
                member.Name,
                DeckFormat.Hours(member.AvailableHours),
                DeckFormat.Hours(member.AssignedHours),
                DeckFormat.Percent(member.UtilisationPercent),
            ]),
        ];

        return new DeckSection(
            DeckSections.Utilisation,
            "team members",
            Paged(rows, DeckLimits.MemberRowsPerSlide, ["Member", "Available hours", "Assigned hours", "Utilisation"], "Team utilisation"));
    }

    private static DeckSection? TopRisksAndGaps(DeckRequest request)
    {
        List<IReadOnlyList<string>> gaps =
        [
            .. request.SkillGaps.Take(DeckLimits.ExecutiveGapRows).Select(gap => (IReadOnlyList<string>)
                ["Skill gap", gap.SkillName, $"{DeckFormat.Count(gap.TaskCount)} tasks, {DeckFormat.Hours(gap.Hours)} h"]),
        ];
        List<IReadOnlyList<string>> risks =
        [
            .. request.Risks.Take(DeckLimits.ExecutiveRiskRows).Select(risk => (IReadOnlyList<string>)[risk.Kind, risk.Subject, risk.Recommendation]),
        ];
        List<IReadOnlyList<string>> rows = [.. gaps, .. risks];
        if (rows.Count == 0)
        {
            return null;
        }

        int hidden = request.SkillGaps.Count - gaps.Count + request.Risks.Count - risks.Count;
        DeckSlide slide = new(SlideKind.Content, "Top risks and skill gaps")
        {
            Table = new DeckTable(["Area", "Subject", "Detail"], rows),
            MoreLine = hidden > 0 ? DeckSection.MoreLine(hidden, "gaps and risks") : null,
        };

        return Single(DeckSections.RisksAndGaps, "gaps and risks", slide);
    }

    private static DeckSection? Decisions(IReadOnlyList<DeckSkillGap> gaps)
    {
        string[] decisions = [.. gaps.Where(gap => !string.IsNullOrWhiteSpace(gap.Recommendation)).Select(gap => $"{gap.SkillName}: {gap.Recommendation}")];
        if (decisions.Length == 0)
        {
            return null;
        }

        int hidden = decisions.Length - DeckLimits.ExecutiveDecisionLines;
        DeckSlide slide = new(SlideKind.Content, "Decisions needed")
        {
            Lines = [.. decisions.Take(DeckLimits.ExecutiveDecisionLines)],
            MoreLine = hidden > 0 ? DeckSection.MoreLine(hidden, "decisions") : null,
        };

        return Single(DeckSections.Decisions, "decisions", slide);
    }

    private static DeckSection? Blueprint(IReadOnlyList<DeckStackChoice> stack)
    {
        if (stack.Count == 0)
        {
            return null;
        }

        List<IReadOnlyList<string>> rows = [.. stack.Select(BlueprintRow)];

        return new DeckSection(
            DeckSections.Blueprint,
            "technology choices",
            Paged(rows, DeckLimits.BlueprintChoicesPerSlide, ["Layer", "Technology", "Origin", "Evidence"], "Technology blueprint", roomy: true));
    }

    private static IReadOnlyList<string> BlueprintRow(DeckStackChoice choice)
    {
        string origin = choice.PotentialGap ? $"{choice.Origin} · Potential gap" : choice.Origin;

        return [choice.Layer, choice.Technology, origin, EvidenceText(choice)];
    }

    private static string EvidenceText(DeckStackChoice choice) =>
        choice.Evidence.Count == 0
            ? choice.Rationale
            : $"“{choice.Evidence[0].Quote}” — {choice.Evidence[0].DocumentName}, {choice.Evidence[0].Location}";

    private static DeckSection Breakdown(IReadOnlyList<DeckEpic> epics)
    {
        List<IReadOnlyList<string>> rows =
        [
            .. epics.SelectMany(epic => epic.Tasks.Select(task => (IReadOnlyList<string>)
            [
                epic.Title,
                task.Title,
                task.SkillName,
                DeckFormat.Hours(task.EstimatedHours),
                AssigneeText(task),
            ])),
        ];

        return new DeckSection(
            DeckSections.Breakdown,
            "tasks",
            Paged(rows, DeckLimits.TaskRowsPerSlide, ["Epic", "Task", "Skill", "Hours", "Assignee"], "Epic and task breakdown"));
    }

    private static string AssigneeText(DeckTask task) =>
        task.Assignments.Count switch
        {
            0 => "Unassigned",
            1 => task.Assignments[0].MemberName,
            _ => string.Join(", ", task.Assignments.Select(assignment => $"{assignment.MemberName} ({DeckFormat.Hours(assignment.Hours)} h)")),
        };

    // One slide per member, several when the member has more rows than a slide holds; each slide's title names the member.
    private static DeckSection? Assignments(DeckRequest request)
    {
        List<DeckSlide> pages = [];
        foreach (DeckMember member in request.Members)
        {
            List<IReadOnlyList<string>> rows =
            [
                .. request.Epics.SelectMany(epic => epic.Tasks)
                    .SelectMany(task => task.Assignments.Where(a => a.MemberName == member.Name).Select(a => (IReadOnlyList<string>)[task.Title, DeckFormat.Hours(a.Hours)])),
            ];
            pages.AddRange(Paged(rows, DeckLimits.AssignmentRowsPerSlide, ["Task", "Hours"], $"Assignments: {member.Name}"));
        }

        List<DeckSlide> withRows = [.. pages.Where(page => page.RowCount > 0)];

        return withRows.Count == 0 ? null : new DeckSection(DeckSections.Assignments, "assignments", withRows);
    }

    private static DeckSection? SkillGaps(IReadOnlyList<DeckSkillGap> gaps)
    {
        if (gaps.Count == 0)
        {
            return null;
        }

        List<IReadOnlyList<string>> rows =
        [
            .. gaps.Select(gap => (IReadOnlyList<string>)[gap.SkillName, DeckFormat.Count(gap.TaskCount), DeckFormat.Hours(gap.Hours), gap.Recommendation]),
        ];

        return new DeckSection(
            DeckSections.SkillGaps,
            "skill gaps",
            Paged(rows, DeckLimits.GapRowsPerSlide, ["Skill", "Tasks", "Hours", "Recommendation"], "Skill gaps"));
    }

    private static DeckSection? Risks(IReadOnlyList<DeckRisk> risks)
    {
        if (risks.Count == 0)
        {
            return null;
        }

        List<IReadOnlyList<string>> rows = [.. risks.Select(risk => (IReadOnlyList<string>)[risk.Kind, risk.Subject, risk.Recommendation])];

        return new DeckSection(DeckSections.Risks, "risks", Paged(rows, DeckLimits.RiskRowsPerSlide, ["Kind", "Subject", "Recommendation"], "Risks"));
    }

    private static List<string> AssumptionLines(DeckRequest request) =>
    [
        $"Capacity ceiling: {DeckFormat.Number(request.Policy.CapacityCeiling * 100)}% of a member's available hours",
        $"Smallest split of a task: {DeckFormat.Hours(request.Policy.MinimumSplitHours)} h",
        $"Largest task: {DeckFormat.Hours(request.Policy.MaxTaskHours)} h",
        $"Project duration: {DeckFormat.Number(request.ProjectWeeks)} weeks",
        $"Plan version {DeckFormat.Count(request.VersionNumber)} created on {DeckFormat.Date(request.VersionCreatedAt)}",
    ];

    // Splits rows into slides of at most pageSize rows. No rows still gives one slide, with the header only.
    private static List<DeckSlide> Paged(List<IReadOnlyList<string>> rows, int pageSize, string[] columns, string title, bool roomy = false)
    {
        if (rows.Count == 0)
        {
            return [new DeckSlide(SlideKind.Content, title) { Table = new DeckTable(columns, []) { Roomy = roomy } }];
        }

        return [.. rows.Chunk(pageSize).Select(chunk => new DeckSlide(SlideKind.Content, title) { Table = new DeckTable(columns, chunk) { Roomy = roomy } })];
    }
}
