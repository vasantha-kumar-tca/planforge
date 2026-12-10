using ReqMapper.Agents.Presentation.Fitting;

namespace ReqMapper.Agents.Presentation.Planning;

/// <summary>How a table cell looks: the usual cell, or one that marks a gap (and says so in words).</summary>
internal enum CellTone
{
    Normal,
    Gap,
}

/// <summary>One table cell.</summary>
/// <param name="Text">The text, already formatted and, when too long for its line cap, shortened.</param>
/// <param name="Tone">How the cell looks.</param>
internal sealed record DeckCell(string Text, CellTone Tone = CellTone.Normal);

/// <summary>One table column.</summary>
/// <param name="Header">The header text.</param>
/// <param name="Numeric">Whether the column holds numbers: right-aligned and exactly as wide as its widest value.</param>
internal sealed record DeckColumn(string Header, bool Numeric = false);

/// <summary>A table on a slide: a header row and the rows, with the column widths the planner measured.</summary>
/// <param name="Columns">The columns.</param>
/// <param name="Rows">The rows; each has one cell per column.</param>
/// <param name="FontSize">The font size of the cells, in points.</param>
/// <param name="GroupFirstColumn">Whether the first column is a group label shown once per group.</param>
/// <param name="ColumnWidths">The width of each column in inches, shared by all pages of the table.</param>
internal sealed record DeckTable(
    IReadOnlyList<DeckColumn> Columns,
    IReadOnlyList<IReadOnlyList<DeckCell>> Rows,
    double FontSize,
    bool GroupFirstColumn,
    IReadOnlyList<double> ColumnWidths)
{
    /// <summary>The measured size of the table. The renderer writes exactly these heights.</summary>
    public TableLayout Layout() =>
        TableFit.Measure([.. Columns.Select(column => column.Header)], [.. Rows.Select(row => (IReadOnlyList<string>)[.. row.Select(cell => cell.Text)])], ColumnWidths, FontSize);
}
