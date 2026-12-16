using PlanForge.Agents.Abstractions.Presentation;
using PlanForge.Agents.Presentation.Fitting;
using PlanForge.Agents.Presentation.Rendering;

namespace PlanForge.Agents.Presentation.Planning;

/// <summary>
/// Builds the chart slides: utilisation per member and hours per missing skill. Values are copied from the request and sorted here;
/// the side panel is C# too (sums, names over the ceiling, the top recommendations). The model writes none of it.
/// </summary>
internal static class ChartSlides
{
    private const string UtilisationTitle = "Team utilisation";
    private const string SkillGapTitle = "Skill gaps";
    private const decimal PercentPerFraction = 100m;
    private const int ChartLabelLines = 2;
    private const string OverCeilingHeading = "Over the ceiling";
    private const string WhatToDoHeading = "What to do";

    /// <summary>
    /// The utilisation chart slides, busiest member first: one slide of the top bars for Executive (with a "more" line), pages of
    /// <see cref="DeckLimits.UtilisationBarsPerChart"/> bars for Technical. A member with no available hours has no percentage, so
    /// the side panel names them and no bar is drawn.
    /// </summary>
    public static IReadOnlyList<DeckSlide> Utilisation(DeckRequest request, bool executive)
    {
        DeckMember[] charted = [.. request.Members.Where(member => member.UtilisationPercent is not null).OrderByDescending(member => member.UtilisationPercent).ThenBy(member => member.Name, StringComparer.Ordinal)];
        if (charted.Length == 0)
        {
            return [];
        }

        IReadOnlyList<DeckFigure> side = [new DeckFigure("Assigned of available hours", AssignedOfAvailable(request.Members), FigureTone.Lead)];
        bool hasMoreLine = executive && charted.Length > DeckLimits.UtilisationBarsPerChart;
        string[] sideLines = SidePanelLines.Fit(side, OverCeilingHeading, UtilisationSideEntries(request, charted), hasMoreLine, DeckLimits.SideLines);
        List<DeckSlide> slides = [];
        foreach (DeckMember[] page in executive ? [[.. charted.Take(DeckLimits.UtilisationBarsPerChart)]] : charted.Chunk(DeckLimits.UtilisationBarsPerChart))
        {
            DeckChart chart = new(
                ChartKind.Utilisation,
                [.. page.Select(member => MemberBar(member, request.Policy.CapacityCeiling))],
                request.Policy.CapacityCeiling,
                side,
                OverCeilingHeading,
                sideLines);
            slides.Add(new DeckSlide(SlideKind.Chart, UtilisationTitle) { Chart = chart });
        }

        int hidden = charted.Length - DeckLimits.UtilisationBarsPerChart;
        if (executive && hidden > 0)
        {
            slides[0] = slides[0] with { MoreLine = DeckSection.MoreLine(hidden, "team member", "team members") };
        }

        return slides;
    }

    /// <summary>The skill gap chart: the gaps with the most hours first, with the side panel of totals and recommendations.</summary>
    public static DeckSlide SkillGaps(DeckRequest request, bool executive)
    {
        DeckSkillGap[] ranked = [.. request.SkillGaps.OrderByDescending(gap => gap.Hours).ThenBy(gap => gap.SkillName, StringComparer.Ordinal)];
        DeckSkillGap[] top = [.. ranked.Take(DeckLimits.SkillGapBars)];
        int hidden = ranked.Length - top.Length;
        bool hasMoreLine = executive && hidden > 0;
        DeckFigure[] side =
        [
            new("Skill gap hours", DeckFormat.Hours(request.Totals.SkillGapHours), FigureTone.Gap),
            new("Tasks affected", DeckFormat.Count(request.Totals.SkillGapTaskCount)),
        ];
        string[] recommendations = [.. top.Take(DeckLimits.SideRecommendations).Select(gap => SideLine($"{gap.SkillName}: {gap.Recommendation}"))];
        DeckChart chart = new(
            ChartKind.SkillGaps,
            [.. top.Select(gap => new DeckChartBar(ChartLabel(gap.SkillName), gap.Hours, OverCeiling: false))],
            Ceiling: null,
            side,
            WhatToDoHeading,
            SidePanelLines.Fit(side, WhatToDoHeading, recommendations, hasMoreLine, DeckLimits.SideLines));

        return new DeckSlide(SlideKind.Chart, SkillGapTitle)
        {
            Chart = chart,
            MoreLine = hasMoreLine ? DeckSection.MoreLine(hidden, "skill gap", "skill gaps") : null,
        };
    }

    private static DeckChartBar MemberBar(DeckMember member, decimal ceiling)
    {
        bool over = IsOver(member, ceiling);

        return new DeckChartBar(ChartLabel(member.Name, over ? " (over)" : string.Empty), Fraction(member), over);
    }

    private static decimal Fraction(DeckMember member) => (member.UtilisationPercent ?? 0) / PercentPerFraction;

    // "Over" is decided on the whole percents the slide shows, so a bar never says "80% (over)" beside an 80% ceiling.
    private static bool IsOver(DeckMember member, decimal ceiling) =>
        DeckFormat.RoundedPercent(member.UtilisationPercent ?? 0) > DeckFormat.RoundedPercent(ceiling * PercentPerFraction);

    private static string ChartLabel(string name, string suffix = "") =>
        TextFit.ShortenBefore(name, suffix, DeckTheme.SmallBodySize, bold: false, DeckTheme.ChartLabelWidth, ChartLabelLines);

    private static string AssignedOfAvailable(IReadOnlyList<DeckMember> members) =>
        $"{DeckFormat.Hours(members.Sum(member => member.AssignedHours))} of {DeckFormat.Hours(members.Sum(member => member.AvailableHours))} h";

    private static List<string> UtilisationSideEntries(DeckRequest request, DeckMember[] charted)
    {
        DeckMember[] over = [.. charted.Where(member => IsOver(member, request.Policy.CapacityCeiling))];
        List<string> entries = over.Length == 0 ? ["Nobody is over the ceiling."] : [.. over.Select(OverLine)];
        string[] noCapacity = [.. request.Members.Where(member => member.UtilisationPercent is null).Select(member => member.Name)];
        if (noCapacity.Length > 0)
        {
            entries.Add(SideLine($"No available hours: {string.Join(", ", noCapacity)}"));
        }

        return entries;
    }

    private static string OverLine(DeckMember member) =>
        TextFit.ShortenBefore(member.Name, $": {DeckFormat.WholePercent(member.UtilisationPercent)}", DeckTheme.SmallBodySize, bold: false, DeckTheme.PanelTextWidth, DeckLimits.ItemLines);

    private static string SideLine(string text) =>
        TextFit.Shorten(text, DeckTheme.SmallBodySize, bold: false, DeckTheme.PanelTextWidth, DeckLimits.ItemLines);
}
