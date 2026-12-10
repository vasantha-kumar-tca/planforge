using ReqMapper.Agents.Presentation.Fitting;
using ReqMapper.Agents.Presentation.Narrative;
using ReqMapper.Agents.Presentation.Planning;

namespace ReqMapper.Agents.Presentation.Rendering;

/// <summary>
/// Draws one planned slide. It decides nothing: the slide holds every figure and row, the narrative holds the prose, and the fitting
/// rule picks a font size or shortens a text so nothing leaves its box (ADR 0056). One method per slide kind.
/// </summary>
internal static class SlideComposer
{
    private const double NarrativeHeight = 1.1;
    private const double NoneFoundTop = 2.4;
    private const double NoneFoundHeight = 2.2;
    private const double NoneFoundInset = 0.4;
    private const double NoneFoundAccentWidth = 0.12;
    private const double TitleBarWidth = 0.28;
    private const double TitleBoxTop = 0.35;
    private const double TitleBoxHeight = 0.9;
    private const double FooterPageWidth = 2.0;
    private const string Separator = " · ";

    /// <summary>The XML of the slide. <paramref name="chartId"/> is the relationship id of the slide's chart part, when it has one.</summary>
    public static string Compose(DeckSlide slide, DeckNarrative narrative, string projectName, int number, int total, string? chartId)
    {
        SlideXml xml = new();
        switch (slide.Kind)
        {
            case SlideKind.Cover:
                DarkSlideComposer.Cover(xml, slide);
                return xml.Build();
            case SlideKind.Divider:
                DarkSlideComposer.Divider(xml, slide);
                return xml.Build();
        }

        AddTitle(xml, slide.Title);
        string? text = TextFor(slide, narrative);
        switch (slide.Kind)
        {
            case SlideKind.Kpi:
                CardSlideComposer.Kpi(xml, slide, text);
                break;
            case SlideKind.Chart:
                ChartSlideComposer.Compose(xml, slide, text, chartId ?? throw new InvalidOperationException("A chart slide needs its chart part."));
                break;
            case SlideKind.Table:
                Table(xml, slide, text);
                break;
            case SlideKind.List:
                CardSlideComposer.List(xml, slide, text);
                break;
            default:
                NoneFound(xml, slide);
                break;
        }

        AddFooter(xml, projectName, number, total);

        return xml.Build();
    }

    /// <summary>The narrative text over a table, chart or list: the first slide of a section reserves room for it.</summary>
    /// <returns>The bottom of the text, as tall as the text is; <see cref="DeckTheme.ContentTop"/> when there is none.</returns>
    public static double AddNarrative(SlideXml xml, string? text)
    {
        if (text is null)
        {
            return DeckTheme.ContentTop;
        }

        FitStep[] steps = TextFit.StepsForHeight(NarrativeHeight - (2 * TableFit.InsetY), DeckTheme.BodyStepSize, DeckTheme.SmallBodySize);
        TextFitResult fit = TextFit.Fit(text, steps, bold: false, DeckTheme.ContentWidth - (2 * TableFit.InsetX));
        double height = TextMeasure.LinesHeight(Math.Max(1, fit.Lines.Count), fit.Points) + (2 * TableFit.InsetY);
        xml.AddText("Narrative", new Box(DeckTheme.Margin, DeckTheme.ContentTop, DeckTheme.ContentWidth, height), [fit.Text], new TextStyle(fit.Points, DeckTheme.TextColor));

        return DeckTheme.ContentTop + height;
    }

    /// <summary>A text that takes the first font size of <paramref name="sizes"/> at which it fits <paramref name="box"/>, else is shortened.</summary>
    public static void AddFitted(SlideXml xml, string name, Box box, string text, string color, params double[] sizes)
    {
        FitStep[] steps = TextFit.StepsForHeight(box.Height - (2 * TableFit.InsetY), sizes);
        TextFitResult fit = TextFit.Fit(text, steps, bold: false, box.Width - (2 * TableFit.InsetX));
        xml.AddText(name, box, [fit.Text], new TextStyle(fit.Points, color));
    }

    private static void AddTitle(SlideXml xml, string title)
    {
        xml.AddRectangle("Title bar", new Box(0, 0.5, TitleBarWidth, 0.62), DeckTheme.PrimaryColor);
        Box box = new(DeckTheme.Margin, TitleBoxTop, DeckTheme.ContentWidth, TitleBoxHeight);
        FitStep[] steps = [new(DeckTheme.TitleSize, 1), new(DeckTheme.TitleStepSize, 2)];
        TextFitResult fit = TextFit.Fit(title, steps, bold: true, box.Width - (2 * TableFit.InsetX));
        xml.AddTitle("title", fit.Text, new TextStyle(fit.Points, DeckTheme.TextColor, Bold: true), box);
    }

    private static void AddFooter(SlideXml xml, string projectName, int number, int total)
    {
        double width = DeckTheme.ContentWidth - FooterPageWidth;
        string label = TextFit.Shorten($"{DeckTheme.Wordmark}{Separator}{projectName}", DeckTheme.FooterSize, bold: false, width - (2 * TableFit.InsetX), 1);
        TextStyle style = new(DeckTheme.FooterSize, DeckTheme.MutedColor);
        xml.AddText("Footer", new Box(DeckTheme.Margin, DeckTheme.FooterTop, width, DeckTheme.FooterHeight), [label], style);
        xml.AddText("Slide number", new Box(DeckTheme.Margin + width, DeckTheme.FooterTop, FooterPageWidth, DeckTheme.FooterHeight), [$"{number} / {total}"], style with { Align = "r" });
    }

    private static void Table(SlideXml xml, DeckSlide slide, string? text)
    {
        AddNarrative(xml, text);
        double top = DeckTheme.ContentTop + (slide.Section is null ? 0 : DeckTheme.NarrativeReserve);
        if (slide.Table is not null)
        {
            xml.AddTable(slide.Table, top);
        }

        AddMoreLine(xml, slide);
    }

    public static void AddMoreLine(SlideXml xml, DeckSlide slide)
    {
        if (slide.MoreLine is not null)
        {
            xml.AddText("More", new Box(DeckTheme.Margin, DeckTheme.MoreLineTop, DeckTheme.ContentWidth, DeckTheme.MoreLineHeight), [slide.MoreLine], new TextStyle(DeckTheme.SmallBodySize, DeckTheme.MutedColor, Italic: true));
        }
    }

    private static void NoneFound(SlideXml xml, DeckSlide slide)
    {
        xml.AddRectangle("Panel", new Box(DeckTheme.Margin, NoneFoundTop, DeckTheme.ContentWidth, NoneFoundHeight), DeckTheme.BackgroundColor, DeckTheme.BorderColor);
        xml.AddRectangle("Accent", new Box(DeckTheme.Margin, NoneFoundTop, NoneFoundAccentWidth, NoneFoundHeight), DeckTheme.PrimaryColor);
        double left = DeckTheme.Margin + NoneFoundInset;
        double width = DeckTheme.ContentWidth - (2 * NoneFoundInset) - (2 * TableFit.InsetX);
        double bottom = xml.AddBlock("Heading", left, NoneFoundTop + NoneFoundInset, width, slide.NoneFoundHeading ?? string.Empty, new TextStyle(DeckTheme.TitleSize, DeckTheme.TextColor, Bold: true));
        xml.AddBlock("Explanation", left, bottom + 0.1, width, slide.NoneFoundText ?? string.Empty, new TextStyle(DeckTheme.BodySize, DeckTheme.MutedColor));
    }

    private static string? TextFor(DeckSlide slide, DeckNarrative narrative)
    {
        if (slide.ShowsSummary)
        {
            return narrative.Summary;
        }

        return slide.Section is null
            ? null
            : narrative.Sections.FirstOrDefault(section => string.Equals(section.Section, slide.Section, StringComparison.Ordinal))?.Text;
    }
}
