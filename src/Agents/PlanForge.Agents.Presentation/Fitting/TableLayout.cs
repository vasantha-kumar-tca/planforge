namespace PlanForge.Agents.Presentation.Fitting;

/// <summary>The measured size of a table: the width of each column and the height of the header and of each row, in inches.</summary>
/// <param name="ColumnWidths">The width of each column.</param>
/// <param name="HeaderHeight">The height of the header row.</param>
/// <param name="RowHeights">The height of each body row.</param>
internal sealed record TableLayout(IReadOnlyList<double> ColumnWidths, double HeaderHeight, IReadOnlyList<double> RowHeights)
{
    /// <summary>The height of the whole table.</summary>
    public double TotalHeight => HeaderHeight + RowHeights.Sum();

    /// <summary>The width of the whole table.</summary>
    public double TotalWidth => ColumnWidths.Sum();
}
