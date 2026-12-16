namespace PlanForge.Agents.Presentation.Planning;

/// <summary>What a slide is. The set is closed: the renderer draws one layout per kind (ADR 0056).</summary>
internal enum SlideKind
{
    /// <summary>The opening slide: tone, project name and plan version on a dark background.</summary>
    Cover,

    /// <summary>A section opener of the Technical deck.</summary>
    Divider,

    /// <summary>Four figure cards, a narrative and a short side list.</summary>
    Kpi,

    /// <summary>A native bar chart with a side panel.</summary>
    Chart,

    /// <summary>A table.</summary>
    Table,

    /// <summary>A numbered list.</summary>
    List,

    /// <summary>A clean "none found" panel for a section that has no rows.</summary>
    NoneFound,
}

/// <summary>
/// One planned slide. C# decides everything on it except the narrative text, which the renderer places by
/// <see cref="Section"/> (and <see cref="ShowsSummary"/>).
/// </summary>
/// <param name="Kind">What the slide is.</param>
/// <param name="Title">The slide title.</param>
internal sealed record DeckSlide(SlideKind Kind, string Title)
{
    /// <summary>The section whose narrative text this slide shows; <see langword="null"/> when it shows none. Only the first slide of a section has it.</summary>
    public string? Section { get; init; }

    /// <summary>Whether the slide shows the narrative summary.</summary>
    public bool ShowsSummary { get; init; }

    /// <summary>A line under the title of the cover.</summary>
    public string? Subtitle { get; init; }

    /// <summary>The figure cards of a Kpi slide.</summary>
    public IReadOnlyList<DeckFigure> Figures { get; init; } = [];

    /// <summary>Plain lines: the side list of a Kpi slide, the items of a List slide, the following slides on a Divider.</summary>
    public IReadOnlyList<string> Lines { get; init; } = [];

    /// <summary>The table; <see langword="null"/> for none.</summary>
    public DeckTable? Table { get; init; }

    /// <summary>The chart of a Chart slide.</summary>
    public DeckChart? Chart { get; init; }

    /// <summary>The big number of a Divider: "01".</summary>
    public string? Number { get; init; }

    /// <summary>The counts under the title of a Divider.</summary>
    public string? Teaser { get; init; }

    /// <summary>The heading of a NoneFound slide: "No skill gaps found".</summary>
    public string? NoneFoundHeading { get; init; }

    /// <summary>The line under the heading of a NoneFound slide.</summary>
    public string? NoneFoundText { get; init; }

    /// <summary>The closing line of a slide whose content was cut at a cap: "N more tasks - see the app for the full list".</summary>
    public string? MoreLine { get; init; }

    /// <summary>The rows this slide holds: table rows, chart bars or list lines.</summary>
    public int RowCount => Table?.Rows.Count ?? Chart?.Bars.Count ?? Lines.Count;
}
