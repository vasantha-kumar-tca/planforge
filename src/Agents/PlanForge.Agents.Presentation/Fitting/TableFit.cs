namespace PlanForge.Agents.Presentation.Fitting;

/// <summary>
/// Measures a table (ADR 0056): column widths from the bold header and the cell text, and each row as tall as its tallest cell.
/// The renderer writes these heights, so PowerPoint never has to grow a row.
/// </summary>
internal static class TableFit
{
    /// <summary>The space between the cell edge and its text, left and right.</summary>
    public const double InsetX = 0.1;

    /// <summary>The space between the cell edge and its text, top and bottom.</summary>
    public const double InsetY = 0.05;

    /// <summary>No column is made wider than this share of the table just to keep one long word on a line.</summary>
    public const double LongestTokenShare = 0.35;

    /// <summary>
    /// The width of each column. Every column is at least as wide as its bold header and its longest unbreakable word (up to
    /// <see cref="LongestTokenShare"/> of the table); numeric columns are exactly as wide as their widest value; the rest of the
    /// width is shared by the mean text width of the other columns.
    /// </summary>
    public static IReadOnlyList<double> ColumnWidths(
        IReadOnlyList<string> headers, IReadOnlyList<bool> numeric, IReadOnlyList<IReadOnlyList<string>> rows, double points, double widthInches)
    {
        int count = headers.Count;
        double[] minimum = new double[count];
        double[] weight = new double[count];
        for (int column = 0; column < count; column++)
        {
            string[] cells = [.. rows.Select(row => row[column])];
            double header = TextMeasure.Width(headers[column], points, bold: true);
            double widest = cells.Select(cell => TextMeasure.Width(cell, points, bold: false)).Prepend(0).Max();
            double token = cells.Prepend(headers[column]).SelectMany(Words).Select(word => TextMeasure.Width(word, points, bold: false)).Prepend(0).Max();
            minimum[column] = numeric[column]
                ? Math.Max(header, widest) + (2 * InsetX)
                : Math.Min(Math.Max(header, token) + (2 * InsetX), widthInches * LongestTokenShare);
            weight[column] = cells.Length == 0 ? 1 : cells.Average(cell => Math.Min(TextMeasure.Width(cell, points, bold: false), widthInches)) + 0.01;
        }

        return Distribute(minimum, weight, numeric, widthInches);
    }

    /// <summary>The height of a row: its tallest cell, at least one line, plus the insets.</summary>
    public static double RowHeight(IReadOnlyList<string> cells, IReadOnlyList<double> columnWidths, double points, bool bold)
    {
        int lines = 1;
        for (int column = 0; column < cells.Count; column++)
        {
            lines = Math.Max(lines, TextMeasure.LineCount(cells[column], points, bold, columnWidths[column] - (2 * InsetX)));
        }

        return TextMeasure.LinesHeight(lines, points) + (2 * InsetY);
    }

    /// <summary>The size of a table whose column widths are already chosen.</summary>
    public static TableLayout Measure(IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<string>> rows, IReadOnlyList<double> columnWidths, double points) =>
        new(columnWidths, RowHeight(headers, columnWidths, points, bold: true), [.. rows.Select(row => RowHeight(row, columnWidths, points, bold: false))]);

    /// <summary>Chooses the column widths and measures the table.</summary>
    public static TableLayout Fit(
        IReadOnlyList<string> headers, IReadOnlyList<bool> numeric, IReadOnlyList<IReadOnlyList<string>> rows, double points, double widthInches) =>
        Measure(headers, rows, ColumnWidths(headers, numeric, rows, points, widthInches), points);

    private static IEnumerable<string> Words(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private static double[] Distribute(double[] minimum, double[] weight, IReadOnlyList<bool> numeric, double widthInches)
    {
        double[] widths = [.. minimum];
        bool[] flexible = [.. numeric.Select(isNumeric => !isNumeric)];
        if (!flexible.Any(isFlexible => isFlexible))
        {
            flexible = [.. flexible.Select(_ => true)];
        }

        double fixedWidth = Enumerable.Range(0, widths.Length).Where(column => !flexible[column]).Sum(column => widths[column]);
        double flexibleMinimum = Enumerable.Range(0, widths.Length).Where(column => flexible[column]).Sum(column => widths[column]);
        if (fixedWidth + flexibleMinimum > widthInches)
        {
            double scale = Math.Max(widthInches - fixedWidth, 0) / flexibleMinimum;
            for (int column = 0; column < widths.Length; column++)
            {
                widths[column] = flexible[column] ? widths[column] * scale : widths[column];
            }

            return widths;
        }

        double spare = widthInches - fixedWidth - flexibleMinimum;
        double totalWeight = Enumerable.Range(0, widths.Length).Where(column => flexible[column]).Sum(column => weight[column]);
        for (int column = 0; column < widths.Length; column++)
        {
            if (flexible[column])
            {
                widths[column] += spare * weight[column] / totalWeight;
            }
        }

        return widths;
    }
}
