namespace ReqMapper.Agents.Presentation.Planning;

/// <summary>What a slide is: the opening slide or a content slide.</summary>
internal enum SlideKind
{
    Title,
    Content,
}

/// <summary>A labelled figure shown large on a slide.</summary>
/// <param name="Label">What the figure is.</param>
/// <param name="Value">The figure, already formatted.</param>
internal sealed record DeckFigure(string Label, string Value);

/// <summary>A table on a slide: a header row and the rows, all text.</summary>
/// <param name="Columns">The column headers.</param>
/// <param name="Rows">The rows; each has one cell per column.</param>
internal sealed record DeckTable(IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<string>> Rows)
{
    /// <summary>Whether the rows are tall enough for text that wraps over several lines, as the evidence quotes of the blueprint do.</summary>
    public bool Roomy { get; init; }
}

/// <summary>
/// One planned slide. C# decides everything on it except the narrative text, which the renderer places by
/// <see cref="Section"/> (and <see cref="ShowsSummary"/>).
/// </summary>
/// <param name="Kind">The opening slide or a content slide.</param>
/// <param name="Title">The slide title.</param>
internal sealed record DeckSlide(SlideKind Kind, string Title)
{
    /// <summary>The section whose narrative text this slide shows; <see langword="null"/> when it shows none. Only the first slide of a section has it.</summary>
    public string? Section { get; init; }

    /// <summary>Whether the slide shows the narrative summary.</summary>
    public bool ShowsSummary { get; init; }

    /// <summary>A line under the title of the opening slide.</summary>
    public string? Subtitle { get; init; }

    /// <summary>The figures shown as tiles.</summary>
    public IReadOnlyList<DeckFigure> Figures { get; init; } = [];

    /// <summary>Plain lines, shown as a list.</summary>
    public IReadOnlyList<string> Lines { get; init; } = [];

    /// <summary>The table; <see langword="null"/> for none.</summary>
    public DeckTable? Table { get; init; }

    /// <summary>The closing line of a slide whose content was cut at a cap: "N more tasks - see the app for the full list".</summary>
    public string? MoreLine { get; init; }

    /// <summary>The rows this slide holds: table rows or list lines.</summary>
    public int RowCount => Table?.Rows.Count ?? Lines.Count;
}
