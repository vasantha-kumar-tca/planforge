namespace PlanForge.Agents.Presentation.Planning;

/// <summary>What a chart shows.</summary>
internal enum ChartKind
{
    /// <summary>Utilisation per team member, as a fraction (0.75 is 75 %).</summary>
    Utilisation,

    /// <summary>Hours of work per missing skill.</summary>
    SkillGaps,
}

/// <summary>One bar of a chart.</summary>
/// <param name="Category">The bar's label, with " (over)" added when it is over the ceiling.</param>
/// <param name="Value">The bar's value.</param>
/// <param name="OverCeiling">Whether the bar is over the capacity ceiling.</param>
internal sealed record DeckChartBar(string Category, decimal Value, bool OverCeiling);

/// <summary>A chart and the panel beside it.</summary>
/// <param name="Kind">What the chart shows.</param>
/// <param name="Bars">The bars, in the order shown (top to bottom).</param>
/// <param name="Ceiling">The capacity ceiling as a fraction, drawn on a utilisation chart; <see langword="null"/> for none.</param>
/// <param name="Side">The figures at the top of the side panel.</param>
/// <param name="SideHeading">The heading above the side lines; <see langword="null"/> for none.</param>
/// <param name="SideLines">The lines in the side panel.</param>
internal sealed record DeckChart(
    ChartKind Kind,
    IReadOnlyList<DeckChartBar> Bars,
    decimal? Ceiling,
    IReadOnlyList<DeckFigure> Side,
    string? SideHeading,
    IReadOnlyList<string> SideLines);
