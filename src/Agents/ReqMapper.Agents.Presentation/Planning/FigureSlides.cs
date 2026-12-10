using ReqMapper.Agents.Abstractions.Presentation;
using ReqMapper.Agents.Presentation.Fitting;
using ReqMapper.Agents.Presentation.Rendering;

namespace ReqMapper.Agents.Presentation.Planning;

/// <summary>Builds the slides that hold figures or short text rather than a table or chart: the cover, dividers, cards, lists and none-found panels.</summary>
internal static class FigureSlides
{
    private const string PlanVersion = "Plan version";
    private const string ListTitleAssumptions = "Assumptions";

    public static DeckSlide Cover(DeckRequest request, string toneLabel) =>
        new(SlideKind.Cover, request.ProjectName)
        {
            Teaser = toneLabel,
            Subtitle = $"{PlanVersion} {DeckFormat.Count(request.VersionNumber)} · {DeckFormat.Date(request.VersionCreatedAt)}",
        };

    public static DeckSlide Summary(DeckRequest request, string title) =>
        new(SlideKind.Kpi, title)
        {
            ShowsSummary = true,
            Figures =
            [
                new("Tasks", DeckFormat.Count(request.Totals.TaskCount), FigureTone.Lead),
                new("Estimated hours", DeckFormat.Hours(request.Totals.EstimatedHours)),
                new("Assigned hours", DeckFormat.Hours(request.Totals.AssignedHours)),
                new("Skill gap hours", DeckFormat.Hours(request.Totals.SkillGapHours), FigureTone.Gap),
            ],
            Lines =
            [
                DeckFormat.Count(request.Totals.EpicCount, "epic", "epics"),
                DeckFormat.Count(request.Totals.StoryCount, "story", "stories"),
                $"{DeckFormat.Hours(request.Totals.UnassignedHours)} unassigned hours",
            ],
        };

    public static DeckSlide Timeline(DeckRequest request) =>
        new(SlideKind.Kpi, "Timeline and effort")
        {
            Figures =
            [
                new("Project weeks", DeckFormat.Number(request.ProjectWeeks), FigureTone.Lead),
                new("Estimated hours", DeckFormat.Hours(request.Totals.EstimatedHours)),
                new("Assigned hours", DeckFormat.Hours(request.Totals.AssignedHours)),
                new("Unassigned hours", DeckFormat.Hours(request.Totals.UnassignedHours)),
            ],
            Lines = [$"{DeckFormat.Hours(request.Totals.SkillGapHours)} skill gap hours"],
        };

    /// <summary>A divider; its list of the sections that follow is left out when the only one has the divider's own name.</summary>
    public static DeckSlide Divider(int number, string title, string teaser, IReadOnlyList<string> following) =>
        new(SlideKind.Divider, title)
        {
            Number = number.ToString("00", System.Globalization.CultureInfo.InvariantCulture),
            Teaser = teaser,
            Lines = following is [var only] && string.Equals(only, title, StringComparison.OrdinalIgnoreCase) ? [] : following,
        };

    public static DeckSlide NoneFound(string title, string heading, string text) =>
        new(SlideKind.NoneFound, title) { NoneFoundHeading = heading, NoneFoundText = text };

    public static DeckSlide NoSkillGaps(string title) =>
        NoneFound(title, "No skill gaps found", "Every task's skill is covered by at least one team member.");

    public static DeckSlide NoRisks(string title) =>
        NoneFound(title, "No risks found", "The plan check found no risks for this version.");

    /// <summary>A numbered list; an item longer than its line cap is shortened to fit its column.</summary>
    public static DeckSlide List(string title, IReadOnlyList<string> items)
    {
        int columns = items.Count > DeckLimits.SingleColumnListItems ? 2 : 1;
        double width = DeckTheme.ListTextWidth(columns);

        return new DeckSlide(SlideKind.List, title)
        {
            Lines = [.. items.Select(item => TextFit.Shorten(item, DeckTheme.BodyStepSize, bold: false, width, DeckLimits.ItemLines))],
        };
    }

    public static DeckSlide Assumptions(DeckRequest request) =>
        List(
            ListTitleAssumptions,
            [
                $"Capacity ceiling: {DeckFormat.Number(request.Policy.CapacityCeiling * 100)}% of a member's available hours",
                $"Smallest split of a task: {DeckFormat.Hours(request.Policy.MinimumSplitHours)} h",
                $"Largest task: {DeckFormat.Hours(request.Policy.MaxTaskHours)} h",
                $"Project duration: {DeckFormat.Number(request.ProjectWeeks)} weeks",
                $"Plan version {DeckFormat.Count(request.VersionNumber)} created on {DeckFormat.Date(request.VersionCreatedAt)}",
            ]);
}
