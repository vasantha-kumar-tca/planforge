using PlanForge.Agents.Presentation.Fitting;
using PlanForge.Agents.Presentation.Rendering;

namespace PlanForge.Agents.Presentation.Planning;

/// <summary>A cell before it is fitted: its text, how it looks, and a marker that must survive shortening.</summary>
/// <param name="Text">The text; shortened when it is too long for the cell's line cap.</param>
/// <param name="Tone">How the cell looks.</param>
/// <param name="Suffix">A marker written after the text, such as " (Potential gap)"; never cut.</param>
internal sealed record CellDraft(string Text, CellTone Tone = CellTone.Normal, string Suffix = "");

/// <summary>Turns the rows of a table into slides: measures the columns, shortens the cells past their line cap, and splits the rows by height.</summary>
internal static class TableSlides
{
    /// <summary>The slides of the table, one per page; none when there are no rows.</summary>
    /// <param name="title">The title every page shares; page numbers are added later.</param>
    /// <param name="columns">The columns.</param>
    /// <param name="rows">The rows, one draft per column.</param>
    /// <param name="style">How the table is set.</param>
    /// <param name="narrativeOnFirstPage">Whether the first page leaves room for the narrative text above the table.</param>
    public static IReadOnlyList<DeckSlide> Build(
        string title, IReadOnlyList<DeckColumn> columns, IReadOnlyList<IReadOnlyList<CellDraft>> rows, TableStyle style, bool narrativeOnFirstPage)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        string[] headers = [.. columns.Select(column => column.Header)];
        IReadOnlyList<double> widths = TableFit.ColumnWidths(
            headers,
            [.. columns.Select(column => column.Numeric)],
            [.. rows.Select(row => (IReadOnlyList<string>)[.. row.Select(cell => cell.Text + cell.Suffix)])],
            style.FontSize,
            DeckTheme.ContentWidth);
        IReadOnlyList<IReadOnlyList<DeckCell>> cells = [.. rows.Select(row => Fit(row, widths, style))];
        TableLayout layout = TableFit.Measure(headers, [.. cells.Select(row => (IReadOnlyList<string>)[.. row.Select(cell => cell.Text)])], widths, style.FontSize);

        double firstTop = DeckTheme.ContentTop + (narrativeOnFirstPage ? DeckTheme.NarrativeReserve : 0);
        IReadOnlyList<RowPage> pages = DeckPaginator.Paginate(layout, DeckTheme.TableBottom - firstTop, DeckTheme.TableBottom - DeckTheme.ContentTop);

        return
        [
            .. pages.Select(page => new DeckSlide(SlideKind.Table, title)
            {
                Table = new DeckTable(columns, [.. cells.Skip(page.Start).Take(page.Count)], style.FontSize, style.GroupFirstColumn, widths),
            }),
        ];
    }

    private static IReadOnlyList<DeckCell> Fit(IReadOnlyList<CellDraft> row, IReadOnlyList<double> widths, TableStyle style) =>
        [
            .. row.Select((cell, column) => new DeckCell(
                TextFit.ShortenBefore(cell.Text, cell.Suffix, style.FontSize, bold: false, widths[column] - (2 * TableFit.InsetX), style.LineCap),
                cell.Tone)),
        ];
}
