using PlanForge.Agents.Abstractions.Presentation;

namespace PlanForge.Agents.Presentation.Planning;

/// <summary>
/// Builds the table slides of each section from the request: which columns, which rows, which cells are marked as gaps. Nothing is
/// computed, only copied and formatted; widths, line caps and pages come from <see cref="TableSlides"/>.
/// </summary>
internal static class TableSections
{
    private const string PotentialGap = " (Potential gap)";
    private const string Unassigned = "Unassigned";

    /// <summary>The Executive stack: mandated technologies beside proposed ones.</summary>
    public static IReadOnlyList<DeckSlide> StackAtAGlance(IReadOnlyList<DeckStackChoice> stack)
    {
        DeckStackChoice[] mandated = [.. stack.Where(StackOrigin.IsMandated)];
        DeckStackChoice[] proposed = [.. stack.Where(choice => !StackOrigin.IsMandated(choice))];
        int rowCount = Math.Max(mandated.Length, proposed.Length);
        IReadOnlyList<IReadOnlyList<CellDraft>> rows = [.. Enumerable.Range(0, rowCount).Select(index => (IReadOnlyList<CellDraft>)[StackCell(mandated, index), StackCell(proposed, index)])];

        return TableSlides.Build("Technology stack at a glance", [new("Mandated"), new("Proposed")], rows, TableStyle.Executive, narrativeOnFirstPage: true);
    }

    /// <summary>The Technical blueprint: every choice with its origin and the first piece of evidence.</summary>
    public static IReadOnlyList<DeckSlide> Blueprint(IReadOnlyList<DeckStackChoice> stack)
    {
        IReadOnlyList<IReadOnlyList<CellDraft>> rows = [.. stack.Select(BlueprintRow)];

        return TableSlides.Build("Technology blueprint", [new("Layer"), new("Technology"), new("Origin"), new("Evidence")], rows, TableStyle.Technical, narrativeOnFirstPage: true);
    }

    /// <summary>The Technical breakdown: every task under its epic.</summary>
    public static IReadOnlyList<DeckSlide> Breakdown(IReadOnlyList<DeckEpic> epics)
    {
        IReadOnlyList<IReadOnlyList<CellDraft>> rows =
        [
            .. epics.SelectMany(epic => epic.Tasks.Select(task => (IReadOnlyList<CellDraft>)
            [
                new(epic.Title),
                new(task.Title),
                new(task.SkillName),
                new(DeckFormat.Hours(task.EstimatedHours)),
                Assignee(task),
            ])),
        ];

        return TableSlides.Build(
            "Epic and task breakdown",
            [new("Epic"), new("Task"), new("Skill"), new("Hours", Numeric: true), new("Assignee")],
            rows,
            TableStyle.Technical.Grouped(),
            narrativeOnFirstPage: true);
    }

    /// <summary>The Technical assignments: the hours of each task under the member who works on it.</summary>
    public static IReadOnlyList<DeckSlide> Assignments(DeckRequest request)
    {
        IReadOnlyList<IReadOnlyList<CellDraft>> rows =
        [
            .. request.Members.SelectMany(member => request.Epics.SelectMany(epic => epic.Tasks)
                .SelectMany(task => task.Assignments.Where(assignment => assignment.MemberName == member.Name)
                    .Select(assignment => (IReadOnlyList<CellDraft>)[new(member.Name), new(task.Title), new(DeckFormat.Hours(assignment.Hours))]))),
        ];

        return TableSlides.Build("Assignments by team member", [new("Member"), new("Task"), new("Hours", Numeric: true)], rows, TableStyle.Technical.Grouped(), narrativeOnFirstPage: true);
    }

    /// <summary>The Technical skill gap table: every gap with its recommendation, after the chart.</summary>
    public static IReadOnlyList<DeckSlide> SkillGapDetails(IReadOnlyList<DeckSkillGap> gaps)
    {
        IReadOnlyList<IReadOnlyList<CellDraft>> rows =
        [
            .. gaps.Select(gap => (IReadOnlyList<CellDraft>)
            [
                new(gap.SkillName),
                new(DeckFormat.Count(gap.TaskCount)),
                new(DeckFormat.Hours(gap.Hours)),
                new(gap.Recommendation),
            ]),
        ];

        return TableSlides.Build(
            "Skill gap details",
            [new("Skill"), new("Tasks", Numeric: true), new("Hours", Numeric: true), new("Recommendation")],
            rows,
            TableStyle.Technical,
            narrativeOnFirstPage: false);
    }

    /// <summary>The risks table; Executive shows the first rows that fit, Technical all of them in pages.</summary>
    public static IReadOnlyList<DeckSlide> Risks(IReadOnlyList<DeckRisk> risks, TableStyle style, string title, bool narrativeOnFirstPage)
    {
        IReadOnlyList<IReadOnlyList<CellDraft>> rows = [.. risks.Select(risk => (IReadOnlyList<CellDraft>)[new(risk.Kind), new(risk.Subject), new(risk.Recommendation)])];

        return TableSlides.Build(title, [new("Kind"), new("Subject"), new("Recommendation")], rows, style, narrativeOnFirstPage);
    }

    private static CellDraft StackCell(DeckStackChoice[] choices, int index) =>
        index >= choices.Length
            ? new CellDraft(string.Empty)
            : new CellDraft(
                $"{choices[index].Layer}: {choices[index].Technology}",
                choices[index].PotentialGap ? CellTone.Gap : CellTone.Normal,
                choices[index].PotentialGap ? PotentialGap : string.Empty);

    private static IReadOnlyList<CellDraft> BlueprintRow(DeckStackChoice choice) =>
    [
        new(choice.Layer),
        new(choice.Technology),
        new(choice.Origin, choice.PotentialGap ? CellTone.Gap : CellTone.Normal, choice.PotentialGap ? " · Potential gap" : string.Empty),
        new(EvidenceText(choice)),
    ];

    private static string EvidenceText(DeckStackChoice choice) =>
        choice.Evidence.Count == 0
            ? choice.Rationale
            : $"“{choice.Evidence[0].Quote}” — {choice.Evidence[0].DocumentName}, {choice.Evidence[0].Location}";

    private static CellDraft Assignee(DeckTask task) =>
        task.Assignments.Count switch
        {
            0 => new CellDraft(Unassigned, CellTone.Gap),
            1 => new CellDraft(task.Assignments[0].MemberName),
            _ => new CellDraft(string.Join(", ", task.Assignments.Select(assignment => $"{assignment.MemberName} ({DeckFormat.Hours(assignment.Hours)} h)"))),
        };
}
