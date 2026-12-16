using PlanForge.Agents.Presentation.Rendering;

namespace PlanForge.Agents.Presentation.Planning;

/// <summary>
/// Chooses the lines of a chart's side panel that fit it (ADR 0056): the measure is the renderer's own, so the panel content never
/// passes the panel's bottom border. When lines are dropped, the last line says how many.
/// </summary>
internal static class SidePanelLines
{
    /// <summary>
    /// All of <paramref name="lines"/> when they fit and are at most <paramref name="maxLines"/>; otherwise the first lines that fit
    /// followed by "and N more", at most <paramref name="maxLines"/> lines in all.
    /// </summary>
    public static string[] Fit(IReadOnlyList<DeckFigure> figures, string? heading, IReadOnlyList<string> lines, bool hasMoreLine, int maxLines)
    {
        double available = ChartPanelLayout.AvailableHeight(hasMoreLine);
        int kept = lines.Count <= maxLines ? lines.Count : maxLines - 1;
        for (; kept >= 0; kept--)
        {
            string[] candidate = kept == lines.Count ? [.. lines] : [.. lines.Take(kept), MoreLine(lines.Count - kept)];
            if (ChartPanelLayout.ContentHeight(figures, heading, candidate) <= available)
            {
                return candidate;
            }
        }

        return [];
    }

    private static string MoreLine(int hidden) => $"and {DeckFormat.Count(hidden)} more";
}
