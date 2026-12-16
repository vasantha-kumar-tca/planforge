using PlanForge.Agents.Presentation.Fitting;
using PlanForge.Agents.Presentation.Planning;

namespace PlanForge.Agents.Presentation.Rendering;

/// <summary>Draws the slides made of cards and short text: the figure cards of a Kpi slide and the numbered items of a List slide.</summary>
internal static class CardSlideComposer
{
    private const double CardWidth = 2.84;
    private const double CardHeight = 2.2;
    private const double CardGap = 0.25;
    private const double CardInset = 0.1;
    private const double CardValueTop = 0.15;
    private const double CardValueHeight = 1.15;
    private const double CardLabelTop = 1.4;
    private const double BelowCardsTop = 3.95;
    private const double NarrativeWidth = 8.2;
    private const double SideLeft = 9.25;
    private const double SideWidth = 3.48;
    private const double SideGap = 0.05;
    private const double SidePadding = 0.1;

    public static void Kpi(SlideXml xml, DeckSlide slide, string? text)
    {
        for (int index = 0; index < slide.Figures.Count; index++)
        {
            Card(xml, slide.Figures[index], DeckTheme.Margin + (index * (CardWidth + CardGap)));
        }

        if (text is not null)
        {
            Box box = new(DeckTheme.Margin, BelowCardsTop, NarrativeWidth, DeckTheme.ContentBottom - BelowCardsTop);
            SlideComposer.AddFitted(xml, "Narrative", box, text, DeckTheme.TextColor, DeckTheme.KpiNarrativeSize, DeckTheme.KpiNarrativeStepSize, DeckTheme.BodySize, DeckTheme.BodyStepSize, DeckTheme.SmallBodySize);
        }

        SideList(xml, slide.Lines);
    }

    public static void List(SlideXml xml, DeckSlide slide, string? text)
    {
        SlideComposer.AddNarrative(xml, text);
        double top = DeckTheme.ContentTop + (slide.Section is null ? 0 : DeckTheme.NarrativeReserve);
        int columns = slide.Lines.Count > DeckLimits.SingleColumnListItems ? 2 : 1;
        int perColumn = (int)Math.Ceiling(slide.Lines.Count / (double)columns);
        double columnWidth = (DeckTheme.ContentWidth - ((columns - 1) * DeckTheme.ListColumnGap)) / columns;
        for (int column = 0; column < columns; column++)
        {
            double left = DeckTheme.Margin + (column * (columnWidth + DeckTheme.ListColumnGap));
            double y = top;
            for (int item = column * perColumn; item < Math.Min(slide.Lines.Count, (column + 1) * perColumn); item++)
            {
                y = Item(xml, item + 1, slide.Lines[item], left, y, columns);
            }
        }

        SlideComposer.AddMoreLine(xml, slide);
    }

    private static double Item(SlideXml xml, int number, string text, double left, double top, int columns)
    {
        xml.AddRectangle("Badge", new Box(left, top, DeckTheme.ListBadge, DeckTheme.ListBadge), DeckTheme.PrimaryDeepColor);
        xml.AddText("Number", new Box(left, top, DeckTheme.ListBadge, DeckTheme.ListBadge), [number.ToString(System.Globalization.CultureInfo.InvariantCulture)], new TextStyle(DeckTheme.BodySize, DeckTheme.OnDarkColor, Bold: true, Align: "ctr"), anchor: "ctr");
        double bottom = xml.AddBlock("Item", left + DeckTheme.ListBadge + DeckTheme.ListBadgeGap, top, DeckTheme.ListTextWidth(columns), text, new TextStyle(DeckTheme.BodyStepSize, DeckTheme.TextColor));

        return Math.Max(bottom, top + DeckTheme.ListBadge) + DeckTheme.ListItemGap;
    }

    private static void Card(SlideXml xml, DeckFigure figure, double left)
    {
        (string fill, string? border, string value, string label) = figure.Tone switch
        {
            FigureTone.Lead => (DeckTheme.PrimaryDeepColor, null, DeckTheme.OnDarkColor, DeckTheme.OnDarkAccentColor),
            FigureTone.Gap => (DeckTheme.GapSurfaceColor, DeckTheme.GapColor, DeckTheme.GapColor, DeckTheme.GapColor),
            _ => (DeckTheme.BackgroundColor, DeckTheme.BorderColor, DeckTheme.PrimaryDeepColor, DeckTheme.MutedColor),
        };
        xml.AddRectangle("Card", new Box(left, DeckTheme.ContentTop, CardWidth, CardHeight), fill, border);
        double textWidth = CardWidth - (2 * CardInset) - (2 * TableFit.InsetX);
        Box valueBox = new(left + CardInset, DeckTheme.ContentTop + CardValueTop, CardWidth - (2 * CardInset), CardValueHeight);
        FitStep[] steps = [new(DeckTheme.KpiValueSize, 1), new(DeckTheme.KpiValueStepSize, 1), new(DeckTheme.KpiValueSmallSize, 1), new(DeckTheme.KpiValueMinSize, 1)];
        TextFitResult fit = TextFit.Fit(figure.Value, steps, bold: true, textWidth);
        xml.AddText("Value", valueBox, [fit.Text], new TextStyle(fit.Points, value, Bold: true), anchor: "ctr");
        xml.AddBlock("Label", left + CardInset, DeckTheme.ContentTop + CardLabelTop, textWidth, figure.Label, new TextStyle(DeckTheme.LabelSize, label));
    }

    private static void SideList(SlideXml xml, IReadOnlyList<string> lines)
    {
        if (lines.Count == 0)
        {
            return;
        }

        TextStyle style = new(DeckTheme.LabelSize, DeckTheme.TextColor);
        double textWidth = SideWidth - (2 * SidePadding);
        double height = (2 * SidePadding) + lines.Sum(line => TextMeasure.LinesHeight(Math.Max(1, TextMeasure.LineCount(line, style.Size, style.Bold, textWidth)), style.Size) + (2 * TableFit.InsetY) + SideGap);
        xml.AddRectangle("Side panel", new Box(SideLeft, BelowCardsTop, SideWidth, height), DeckTheme.BackgroundColor, DeckTheme.BorderColor);
        double top = BelowCardsTop + SidePadding;
        foreach (string line in lines)
        {
            top = xml.AddBlock("Side line", SideLeft + SidePadding - TableFit.InsetX, top, textWidth, line, style) + SideGap;
        }
    }
}
