using PlanForge.Agents.Presentation.Fitting;
using PlanForge.Agents.Presentation.Planning;

namespace PlanForge.Agents.Presentation.Rendering;

/// <summary>Draws the slides on the dark layouts: the cover and the section dividers of the Technical deck. Their decoration is in the layouts.</summary>
internal static class DarkSlideComposer
{
    private const double TextLeft = 0.9;
    private const double CoverTextWidth = 7.8;
    private const double CoverTitleTop = 2.4;
    private const double CoverTitleMaxHeight = 2.5;
    private const double CoverGroupGap = 0.15;
    private const double CoverWordmarkTop = 0.6;
    private const double CoverToneTop = 1.8;
    private const double DividerNumberTop = 1.5;
    private const double DividerNumberHeight = 1.95;
    private const double DividerTitleTop = 3.7;
    private const double DividerTitleWidth = 7.6;
    private const double DividerTitleHeight = 1.6;
    private const double DividerTeaserTop = 5.4;
    private const double DividerListLeft = 8.9;
    private const double DividerListTop = 4.5;
    private const double DividerListTextWidth = 3.6;
    private const double DividerListGap = 0.05;

    public static void Cover(SlideXml xml, DeckSlide slide)
    {
        xml.AddText("Wordmark", new Box(TextLeft, CoverWordmarkTop, CoverTextWidth, 0.4), [DeckTheme.Wordmark], new TextStyle(DeckTheme.WordmarkSize, DeckTheme.OnDarkColor, Bold: true));
        xml.AddText("Tone", new Box(TextLeft, CoverToneTop, CoverTextWidth, 0.5), [slide.Teaser ?? string.Empty], new TextStyle(DeckTheme.CoverToneSize, DeckTheme.OnDarkAccentColor, Bold: true));
        FitStep[] steps = TextFit.StepsForHeight(CoverTitleMaxHeight - (2 * TableFit.InsetY), DeckTheme.CoverTitleSize, DeckTheme.CoverTitleStepSize, DeckTheme.CoverTitleMinSize);
        TextFitResult fit = TextFit.Fit(slide.Title, steps, bold: true, CoverTextWidth - (2 * TableFit.InsetX));
        double titleHeight = TextMeasure.LinesHeight(Math.Max(1, fit.Lines.Count), fit.Points) + (2 * TableFit.InsetY);
        xml.AddTitle("ctrTitle", fit.Text, new TextStyle(fit.Points, DeckTheme.OnDarkColor, Bold: true), new Box(TextLeft, CoverTitleTop, CoverTextWidth, titleHeight), anchor: "t");
        xml.AddText("Version", new Box(TextLeft, CoverTitleTop + titleHeight + CoverGroupGap, CoverTextWidth, 0.5), [slide.Subtitle ?? string.Empty], new TextStyle(DeckTheme.CoverVersionSize, DeckTheme.OnDarkMutedColor));
    }

    public static void Divider(SlideXml xml, DeckSlide slide)
    {
        xml.AddText("Number", new Box(TextLeft, DividerNumberTop, DividerTitleWidth, DividerNumberHeight), [slide.Number ?? string.Empty], new TextStyle(DeckTheme.DividerNumberSize, DeckTheme.OnDarkAccentColor, Bold: true), anchor: "b");
        Box titleBox = new(TextLeft, DividerTitleTop, DividerTitleWidth, DividerTitleHeight);
        FitStep[] steps = TextFit.StepsForHeight(DividerTitleHeight - (2 * TableFit.InsetY), DeckTheme.DividerTitleSize, DeckTheme.DividerTitleStepSize, DeckTheme.DividerTitleMinSize);
        TextFitResult fit = TextFit.Fit(slide.Title, steps, bold: true, DividerTitleWidth - (2 * TableFit.InsetX));
        xml.AddTitle("title", fit.Text, new TextStyle(fit.Points, DeckTheme.OnDarkColor, Bold: true), titleBox);
        xml.AddBlock("Teaser", TextLeft, DividerTeaserTop, DividerTitleWidth - (2 * TableFit.InsetX), slide.Teaser ?? string.Empty, new TextStyle(DeckTheme.DividerTeaserSize, DeckTheme.OnDarkMutedColor));
        DividerList(xml, slide.Lines);
    }

    private static void DividerList(SlideXml xml, IReadOnlyList<string> lines)
    {
        if (lines.Count == 0)
        {
            return;
        }

        double top = xml.AddBlock("In this section", DividerListLeft, DividerListTop, DividerListTextWidth, "In this section", new TextStyle(DeckTheme.LabelSize, DeckTheme.OnDarkAccentColor, Bold: true));
        foreach (string line in lines)
        {
            top = xml.AddBlock("Following slide", DividerListLeft, top + DividerListGap, DividerListTextWidth, line, new TextStyle(DeckTheme.LabelSize, DeckTheme.OnDarkColor));
        }
    }
}
