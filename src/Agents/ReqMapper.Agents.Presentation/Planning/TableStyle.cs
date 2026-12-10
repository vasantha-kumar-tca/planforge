namespace ReqMapper.Agents.Presentation.Planning;

/// <summary>How a table of a tone is set: the font size of its cells, how many lines a cell may take, and whether the first column groups rows.</summary>
/// <param name="FontSize">The font size of the cells, in points.</param>
/// <param name="LineCap">The most lines a cell may take.</param>
/// <param name="GroupFirstColumn">Whether the first column is a group label shown once per group.</param>
internal sealed record TableStyle(double FontSize, int LineCap, bool GroupFirstColumn = false)
{
    /// <summary>The table style of the Executive deck: larger text, fewer lines.</summary>
    public static TableStyle Executive { get; } = new(Rendering.DeckTheme.ExecutiveTableSize, DeckLimits.ExecutiveCellLines);

    /// <summary>The table style of the Technical deck: denser text.</summary>
    public static TableStyle Technical { get; } = new(Rendering.DeckTheme.TechnicalTableSize, DeckLimits.TechnicalCellLines);

    /// <summary>The same style with the first column as a group label.</summary>
    public TableStyle Grouped() => this with { GroupFirstColumn = true };
}
