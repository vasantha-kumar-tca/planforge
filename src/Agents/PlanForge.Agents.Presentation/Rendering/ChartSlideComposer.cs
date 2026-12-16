using PlanForge.Agents.Presentation.Fitting;
using PlanForge.Agents.Presentation.Planning;

namespace PlanForge.Agents.Presentation.Rendering;

/// <summary>Draws a chart slide: the native chart, the ceiling line of a utilisation chart, and the side panel of figures and lines.</summary>
internal static class ChartSlideComposer
{
    private const double ChartTop = 1.55;
    private const double CeilingLabelWidth = 1.8;
    private const double CeilingLabelHeight = 0.3;

    public static void Compose(SlideXml xml, DeckSlide slide, string? text, string chartId)
    {
        DeckChart chart = slide.Chart ?? throw new InvalidOperationException("A chart slide needs a chart.");
        double narrativeBottom = SlideComposer.AddNarrative(xml, text);
        double top = text is null ? ChartTop : narrativeBottom + DeckTheme.NarrativeGap;
        double bottom = slide.MoreLine is null ? DeckTheme.ContentBottom : DeckTheme.MoreLineTop - ChartPanelLayout.BlockGap;
        Box frame = new(DeckTheme.Margin, top, DeckTheme.ChartWidth, bottom - top);

        if (chart.Ceiling is { } ceiling)
        {
            (double plotTop, double plotHeight) = ChartXml.PlotRange(frame);
            xml.AddVerticalLine("Capacity ceiling", ChartXml.ValueX(frame, chart, ceiling), plotTop, plotHeight, DeckTheme.OverColor);
        }

        xml.AddRaw(ChartXml.GraphicFrame(xml.NextId(), chartId, frame, ChartXml.Description(chart)));
        if (chart.Ceiling is { } label)
        {
            CeilingLabel(xml, frame, chart, label);
        }

        Panel(xml, chart, new Box(DeckTheme.PanelLeft, top, DeckTheme.PanelWidth, bottom - top));
        SlideComposer.AddMoreLine(xml, slide);
    }

    private static void CeilingLabel(SlideXml xml, Box frame, DeckChart chart, decimal ceiling)
    {
        double x = ChartXml.ValueX(frame, chart, ceiling);
        double left = Math.Min(x - (CeilingLabelWidth / 2), frame.Left + frame.Width - CeilingLabelWidth);
        xml.AddText("Ceiling label", new Box(left, frame.Top, CeilingLabelWidth, CeilingLabelHeight), [$"Ceiling {DeckFormat.WholePercent(ceiling * 100)}"], new TextStyle(DeckTheme.SmallBodySize, DeckTheme.OverColor, Bold: true, Align: "ctr"));
    }

    private static void Panel(SlideXml xml, DeckChart chart, Box panel)
    {
        xml.AddRectangle("Side panel", panel, DeckTheme.BackgroundColor, DeckTheme.BorderColor);
        double left = panel.Left + ChartPanelLayout.Padding - TableFit.InsetX;
        double top = panel.Top + ChartPanelLayout.Padding;
        foreach (DeckFigure figure in chart.Side)
        {
            top = Figure(xml, figure, left, top);
        }

        if (chart.SideHeading is not null)
        {
            top = xml.AddBlock("Heading", left, top + ChartPanelLayout.SectionGap, DeckTheme.PanelTextWidth, chart.SideHeading, new TextStyle(DeckTheme.LabelSize, DeckTheme.TextColor, Bold: true));
        }

        foreach (string line in chart.SideLines)
        {
            top = xml.AddBlock("Side line", left, top + ChartPanelLayout.BlockGap, DeckTheme.PanelTextWidth, line, new TextStyle(DeckTheme.SmallBodySize, DeckTheme.TextColor));
        }
    }

    private static double Figure(SlideXml xml, DeckFigure figure, double left, double top)
    {
        string color = figure.Tone == FigureTone.Gap ? DeckTheme.GapColor : DeckTheme.PrimaryDeepColor;
        TextFitResult fit = ChartPanelLayout.FigureFit(figure.Value);
        double height = ChartPanelLayout.FigureValueHeight(fit);
        xml.AddText("Figure", new Box(left, top, DeckTheme.PanelTextWidth + (2 * TableFit.InsetX), height), [fit.Text], new TextStyle(fit.Points, color, Bold: true));

        return xml.AddBlock("Figure label", left, top + height, DeckTheme.PanelTextWidth, figure.Label, new TextStyle(DeckTheme.FigureLabelSize, DeckTheme.MutedColor)) + ChartPanelLayout.BlockGap;
    }
}
