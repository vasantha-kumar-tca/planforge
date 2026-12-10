using ReqMapper.Agents.Presentation.Fitting;
using ReqMapper.Agents.Presentation.Planning;

namespace ReqMapper.Agents.Presentation.Rendering;

/// <summary>
/// The measure of the side panel of a chart slide: how high each figure, heading and line is, and how much room the panel has. The
/// planner uses it to decide how many lines the panel holds; the composer uses it to place them, so the two always agree.
/// </summary>
internal static class ChartPanelLayout
{
    public const double Padding = 0.15;
    public const double BlockGap = 0.05;
    public const double SectionGap = 0.15;

    /// <summary>
    /// The room for content inside the panel, in the worst case: the chart starts below a full narrative and, when
    /// <paramref name="hasMoreLine"/>, ends above the "more" line. The panel is never smaller than this.
    /// </summary>
    public static double AvailableHeight(bool hasMoreLine)
    {
        double top = DeckTheme.ContentTop + DeckTheme.NarrativeReserve;
        double bottom = hasMoreLine ? DeckTheme.MoreLineTop - BlockGap : DeckTheme.ContentBottom;

        return bottom - top - (2 * Padding);
    }

    /// <summary>The font size of a figure's value: the largest that fits the panel on one line, else shortened.</summary>
    public static TextFitResult FigureFit(string value)
    {
        FitStep[] steps = [new(DeckTheme.TitleSize, 1), new(DeckTheme.TitleStepSize, 1), new(DeckTheme.PanelFigureStepSize, 1), new(DeckTheme.BodySize, 1)];

        return TextFit.Fit(value, steps, bold: true, DeckTheme.PanelTextWidth);
    }

    /// <summary>The height of a figure's value box.</summary>
    public static double FigureValueHeight(TextFitResult fit) => TextMeasure.LineHeight(fit.Points) + (2 * TableFit.InsetY);

    /// <summary>The height of a text box that holds <paramref name="text"/> at the width of the panel's text.</summary>
    public static double BlockHeight(string text, double points, bool bold) =>
        TextMeasure.LinesHeight(Math.Max(1, TextMeasure.LineCount(text, points, bold, DeckTheme.PanelTextWidth)), points) + (2 * TableFit.InsetY);

    /// <summary>The height of the figures, the heading and the lines together, with the gaps the composer leaves between them.</summary>
    public static double ContentHeight(IReadOnlyList<DeckFigure> figures, string? heading, IReadOnlyList<string> lines)
    {
        double height = figures.Sum(figure => FigureValueHeight(FigureFit(figure.Value)) + BlockHeight(figure.Label, DeckTheme.FigureLabelSize, bold: false) + BlockGap);
        if (heading is not null)
        {
            height += SectionGap + BlockHeight(heading, DeckTheme.LabelSize, bold: true);
        }

        return height + lines.Sum(line => BlockGap + BlockHeight(line, DeckTheme.SmallBodySize, bold: false));
    }
}
