using ReqMapper.Agents.Presentation.Fitting;

namespace ReqMapper.Agents.Presentation.Planning;

/// <summary>The rows one page of a table holds: the first row's index and how many rows follow it.</summary>
/// <param name="Start">The index of the first row.</param>
/// <param name="Count">The number of rows.</param>
internal readonly record struct RowPage(int Start, int Count);

/// <summary>
/// Splits a measured table into pages by height (ADR 0056): a page takes rows until the next row would cross the bottom. A row is
/// never split, and a page always holds at least one row, so a row taller than a page still gets a page of its own.
/// </summary>
internal static class DeckPaginator
{
    /// <summary>The pages of <paramref name="layout"/>; none when the table has no rows.</summary>
    /// <param name="layout">The measured table.</param>
    /// <param name="firstPageHeight">The height the first page's table may have, header included.</param>
    /// <param name="laterPageHeight">The height a later page's table may have, header included.</param>
    public static IReadOnlyList<RowPage> Paginate(TableLayout layout, double firstPageHeight, double laterPageHeight)
    {
        ArgumentNullException.ThrowIfNull(layout);

        List<RowPage> pages = [];
        int start = 0;
        while (start < layout.RowHeights.Count)
        {
            double available = pages.Count == 0 ? firstPageHeight : laterPageHeight;
            double height = layout.HeaderHeight;
            int count = 0;
            while (start + count < layout.RowHeights.Count && (count == 0 || height + layout.RowHeights[start + count] <= available))
            {
                height += layout.RowHeights[start + count];
                count++;
            }

            pages.Add(new RowPage(start, count));
            start += count;
        }

        return pages;
    }
}
