using DocumentFormat.OpenXml.Packaging;
using ReqMapper.Agents.Presentation.Fitting;
using Dml = DocumentFormat.OpenXml.Drawing;
using Pml = DocumentFormat.OpenXml.Presentation;

namespace ReqMapper.Agents.Presentation.Rendering;

/// <summary>The three layouts a deck uses, once they are in the presentation.</summary>
/// <param name="Cover">The opening slide: dark, with the tone, the project name and the version.</param>
/// <param name="Divider">A section opener: dark, with a big number and a title.</param>
/// <param name="Content">Every other slide: a title with a purple bar and a footer rule.</param>
internal sealed record DeckLayouts(SlideLayoutPart Cover, SlideLayoutPart Divider, SlideLayoutPart Content);

/// <summary>
/// The look of every deck, built in code (ADR 0051, ADR 0056): 16:9, the design system's colours on white content slides and on dark
/// cover and divider slides, Aptos, and the geometry of each slide kind. Every value is a named constant here, so a pull request shows
/// each change to the look as text. The font is named, not embedded: a machine without it shows a substitute sans-serif font, which
/// is why the text measure assumes widths at or above Arial.
/// </summary>
internal static class DeckTheme
{
    // Colours: the tokens of src/web/src/styles.scss (light theme), without the leading #.
    public const string TextColor = "1A1530";
    public const string InkColor = "1A1530";
    public const string MutedColor = "57536B";
    public const string PrimaryColor = "7C3AED";
    public const string PrimaryHoverColor = "6D28D9";
    public const string PrimaryDeepColor = "5B21B6";
    public const string SurfaceColor = "FFFFFF";
    public const string BackgroundColor = "F5F3FF";
    public const string BorderColor = "E6E3F2";
    public const string BorderStrongColor = "77718C";
    public const string GapColor = "9A3412";
    public const string GapSurfaceColor = "FFEDD5";
    public const string OverColor = "B3261E";
    public const string OnDarkColor = "FFFFFF";
    public const string OnDarkAccentColor = "C4B5FD";
    public const string OnDarkMutedColor = "A9A3BF";

    public const string FontName = "Aptos";
    public const string Wordmark = "ReqMapper";

    // Sizes in points.
    public const double CoverTitleSize = 48;
    public const double CoverTitleStepSize = 40;
    public const double CoverTitleMinSize = 32;
    public const double CoverToneSize = 20;
    public const double CoverVersionSize = 16;
    public const double DividerNumberSize = 110;
    public const double DividerTitleSize = 44;
    public const double DividerTitleStepSize = 36;
    public const double DividerTitleMinSize = 32;
    public const double DividerTeaserSize = 20;
    public const double KpiValueSize = 48;
    public const double KpiValueStepSize = 36;
    public const double KpiValueSmallSize = 28;
    public const double KpiValueMinSize = 24;
    public const double KpiNarrativeSize = 20;
    public const double KpiNarrativeStepSize = 18;
    public const double PanelFigureStepSize = 20;
    public const double FigureLabelSize = 12;
    public const double WordmarkSize = 14;
    public const double TitleSize = 28;
    public const double TitleStepSize = 24;
    public const double BodySize = 16;
    public const double BodyStepSize = 14;
    public const double SmallBodySize = 12;
    public const double LabelSize = 14;
    public const double FooterSize = 10;
    public const double TechnicalTableSize = 12;
    public const double ExecutiveTableSize = 14;

    // Geometry in inches; the slide is 13.333 x 7.5 (16:9).
    public const double SlideWidth = 13.333;
    public const double SlideHeight = 7.5;
    public const double Margin = 0.6;
    public const double ContentWidth = 12.13;
    public const double TitleTop = 0.28;
    public const double TitleHeight = 1.05;
    public const double ContentTop = 1.45;

    /// <summary>The lowest point of any content on a slide; the footer rule is below it.</summary>
    public const double ContentBottom = 6.85;

    /// <summary>The lowest point of a table: above the line that says how many rows were left out.</summary>
    public const double TableBottom = 6.55;
    public const double MoreLineTop = 6.62;
    public const double MoreLineHeight = 0.3;
    public const double FooterRuleTop = 7.0;
    public const double FooterTop = 7.05;
    public const double FooterHeight = 0.3;

    /// <summary>The room kept above a table, chart or list for the narrative text of the first slide of a section: five lines of 12 points and a gap.</summary>
    public const double NarrativeReserve = 1.2;
    public const double NarrativeBoxHeight = 1.1;
    public const double NarrativeGap = 0.1;

    /// <summary>The side panel of a chart slide.</summary>
    public const double PanelLeft = 9.35;
    public const double PanelWidth = 3.38;
    public const double PanelInset = 0.15;

    /// <summary>The width of the chart on a chart slide, and of the category labels inside it.</summary>
    public const double ChartWidth = 8.5;
    public const double ChartLabelWidth = 2.4;

    /// <summary>A numbered list: the badge, the gap between badge and text, and the gap between columns.</summary>
    public const double ListBadge = 0.5;
    public const double ListBadgeGap = 0.15;
    public const double ListColumnGap = 0.4;
    public const double ListItemGap = 0.15;

    /// <summary>The width of a list item's text when the list has <paramref name="columns"/> columns.</summary>
    public static double ListTextWidth(int columns) =>
        ((ContentWidth - ((columns - 1) * ListColumnGap)) / columns) - ListBadge - ListBadgeGap - (2 * TableFit.InsetX);

    /// <summary>The width of text in the side panel of a chart slide.</summary>
    public const double PanelTextWidth = PanelWidth - (2 * PanelInset);

    internal const string Namespaces =
        "xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" "
        + "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\" "
        + "xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\"";

    internal const string GroupHeader =
        "<p:nvGrpSpPr><p:cNvPr id=\"1\" name=\"\"/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr>"
        + "<p:grpSpPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"0\" cy=\"0\"/><a:chOff x=\"0\" y=\"0\"/><a:chExt cx=\"0\" cy=\"0\"/></a:xfrm></p:grpSpPr>";

    /// <summary>The English-language name the presentation shows for the theme.</summary>
    private const string ThemeName = "ReqMapper";

    /// <summary>Adds the theme, the master and the three layouts to <paramref name="presentation"/>.</summary>
    public static DeckLayouts Install(PresentationPart presentation)
    {
        ThemePart themePart = presentation.AddNewPart<ThemePart>();
        themePart.Theme = new Dml.Theme(ThemeXml());

        SlideMasterPart master = presentation.AddNewPart<SlideMasterPart>();
        master.AddPart(themePart);

        SlideLayoutPart cover = AddLayout(master, CoverLayoutXml());
        SlideLayoutPart divider = AddLayout(master, DividerLayoutXml());
        SlideLayoutPart content = AddLayout(master, ContentLayoutXml());
        master.SlideMaster = new Pml.SlideMaster(MasterXml(master.GetIdOfPart(cover), master.GetIdOfPart(divider), master.GetIdOfPart(content)));

        return new DeckLayouts(cover, divider, content);
    }

    /// <summary>The relationship id of the slide master in the presentation part.</summary>
    public static string MasterId(PresentationPart presentation) => presentation.GetIdOfPart(presentation.SlideMasterParts.Single());

    public static long Emu(double inches) => (long)Math.Round(inches * 914400);

    private static SlideLayoutPart AddLayout(SlideMasterPart master, string xml)
    {
        SlideLayoutPart layout = master.AddNewPart<SlideLayoutPart>();
        layout.SlideLayout = new Pml.SlideLayout(xml);
        layout.AddPart(master);

        return layout;
    }

    private static string ThemeXml() =>
        $"""
        <a:theme xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" name="{ThemeName}">
          <a:themeElements>
            <a:clrScheme name="{ThemeName}">
              <a:dk1><a:srgbClr val="{TextColor}"/></a:dk1>
              <a:lt1><a:srgbClr val="{SurfaceColor}"/></a:lt1>
              <a:dk2><a:srgbClr val="{MutedColor}"/></a:dk2>
              <a:lt2><a:srgbClr val="{BackgroundColor}"/></a:lt2>
              <a:accent1><a:srgbClr val="{PrimaryColor}"/></a:accent1>
              <a:accent2><a:srgbClr val="{PrimaryDeepColor}"/></a:accent2>
              <a:accent3><a:srgbClr val="{GapColor}"/></a:accent3>
              <a:accent4><a:srgbClr val="{BorderStrongColor}"/></a:accent4>
              <a:accent5><a:srgbClr val="{BorderColor}"/></a:accent5>
              <a:accent6><a:srgbClr val="{OverColor}"/></a:accent6>
              <a:hlink><a:srgbClr val="{PrimaryColor}"/></a:hlink>
              <a:folHlink><a:srgbClr val="{PrimaryHoverColor}"/></a:folHlink>
            </a:clrScheme>
            <a:fontScheme name="{ThemeName}">
              <a:majorFont><a:latin typeface="{FontName}"/><a:ea typeface=""/><a:cs typeface=""/></a:majorFont>
              <a:minorFont><a:latin typeface="{FontName}"/><a:ea typeface=""/><a:cs typeface=""/></a:minorFont>
            </a:fontScheme>
            <a:fmtScheme name="{ThemeName}">
              <a:fillStyleLst>
                <a:solidFill><a:schemeClr val="phClr"/></a:solidFill>
                <a:solidFill><a:schemeClr val="phClr"/></a:solidFill>
                <a:solidFill><a:schemeClr val="phClr"/></a:solidFill>
              </a:fillStyleLst>
              <a:lnStyleLst>
                <a:ln w="6350" cap="flat" cmpd="sng" algn="ctr"><a:solidFill><a:schemeClr val="phClr"/></a:solidFill><a:prstDash val="solid"/></a:ln>
                <a:ln w="12700" cap="flat" cmpd="sng" algn="ctr"><a:solidFill><a:schemeClr val="phClr"/></a:solidFill><a:prstDash val="solid"/></a:ln>
                <a:ln w="19050" cap="flat" cmpd="sng" algn="ctr"><a:solidFill><a:schemeClr val="phClr"/></a:solidFill><a:prstDash val="solid"/></a:ln>
              </a:lnStyleLst>
              <a:effectStyleLst>
                <a:effectStyle><a:effectLst/></a:effectStyle>
                <a:effectStyle><a:effectLst/></a:effectStyle>
                <a:effectStyle><a:effectLst/></a:effectStyle>
              </a:effectStyleLst>
              <a:bgFillStyleLst>
                <a:solidFill><a:schemeClr val="phClr"/></a:solidFill>
                <a:solidFill><a:schemeClr val="phClr"/></a:solidFill>
                <a:solidFill><a:schemeClr val="phClr"/></a:solidFill>
              </a:bgFillStyleLst>
            </a:fmtScheme>
          </a:themeElements>
        </a:theme>
        """;

    private static string MasterXml(string coverLayoutId, string dividerLayoutId, string contentLayoutId) =>
        $"""
        <p:sldMaster {Namespaces}>
          <p:cSld>
            <p:bg><p:bgPr><a:solidFill><a:schemeClr val="bg1"/></a:solidFill><a:effectLst/></p:bgPr></p:bg>
            <p:spTree>
              {GroupHeader}
              {Placeholder(2, "Title", "type=\"title\"", Box(Margin, TitleTop, ContentWidth, TitleHeight), "Title")}
              {Placeholder(3, "Text", "type=\"body\" idx=\"1\"", Box(Margin, ContentTop, ContentWidth, ContentBottom - ContentTop), "Text")}
            </p:spTree>
          </p:cSld>
          <p:clrMap bg1="lt1" tx1="dk1" bg2="lt2" tx2="dk2" accent1="accent1" accent2="accent2" accent3="accent3" accent4="accent4" accent5="accent5" accent6="accent6" hlink="hlink" folHlink="folHlink"/>
          <p:sldLayoutIdLst>
            <p:sldLayoutId id="2147483649" r:id="{coverLayoutId}"/>
            <p:sldLayoutId id="2147483650" r:id="{dividerLayoutId}"/>
            <p:sldLayoutId id="2147483651" r:id="{contentLayoutId}"/>
          </p:sldLayoutIdLst>
          <p:txStyles>
            <p:titleStyle>
              <a:lvl1pPr algn="l"><a:lnSpc><a:spcPct val="100000"/></a:lnSpc><a:spcBef><a:spcPct val="0"/></a:spcBef><a:buNone/><a:defRPr sz="{Hundredths(TitleSize)}" b="1"><a:solidFill><a:schemeClr val="tx1"/></a:solidFill><a:latin typeface="+mj-lt"/></a:defRPr></a:lvl1pPr>
            </p:titleStyle>
            <p:bodyStyle>
              <a:lvl1pPr marL="0" indent="0" algn="l"><a:lnSpc><a:spcPct val="100000"/></a:lnSpc><a:spcBef><a:spcPts val="0"/></a:spcBef><a:buNone/><a:defRPr sz="{Hundredths(BodySize)}"><a:solidFill><a:schemeClr val="tx1"/></a:solidFill><a:latin typeface="+mn-lt"/></a:defRPr></a:lvl1pPr>
            </p:bodyStyle>
            <p:otherStyle>
              <a:defPPr><a:defRPr lang="en-US"/></a:defPPr>
              <a:lvl1pPr marL="0" algn="l"><a:defRPr sz="{Hundredths(BodySize)}"><a:solidFill><a:schemeClr val="tx1"/></a:solidFill><a:latin typeface="+mn-lt"/></a:defRPr></a:lvl1pPr>
            </p:otherStyle>
          </p:txStyles>
        </p:sldMaster>
        """;

    private static string CoverLayoutXml() =>
        $"""
        <p:sldLayout {Namespaces} type="title" preserve="1">
          <p:cSld name="Cover">
            {DarkBackground}
            <p:spTree>
              {GroupHeader}
              {Rectangle(2, "Band", 0, 0, 0.28, SlideHeight, PrimaryColor)}
              {Rectangle(3, "Block", 9.43, 0, SlideWidth - 9.43, SlideHeight, PrimaryColor)}
              {Rectangle(4, "Square", 10.4, 4.3, 2.0, 2.0, PrimaryDeepColor)}
              {Placeholder(5, "Title", "type=\"ctrTitle\"", Box(0.9, 2.4, 7.8, 2.5), "Title")}
              {Placeholder(6, "Subtitle", "type=\"subTitle\" idx=\"1\"", Box(0.9, 5.2, 7.8, 0.5), "Subtitle")}
            </p:spTree>
          </p:cSld>
          <p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr>
        </p:sldLayout>
        """;

    private static string DividerLayoutXml() =>
        $"""
        <p:sldLayout {Namespaces} type="secHead" preserve="1">
          <p:cSld name="Divider">
            {DarkBackground}
            <p:spTree>
              {GroupHeader}
              {Rectangle(2, "Band", 0, 0, 0.28, SlideHeight, PrimaryColor)}
              {Rectangle(3, "Edge", SlideWidth - 0.45, 0, 0.45, SlideHeight, PrimaryColor)}
              {Rectangle(4, "Rule", 0.9, 3.55, 1.6, 0.06, PrimaryColor)}
              {Placeholder(5, "Title", "type=\"title\"", Box(0.9, 3.7, 7.6, 1.6), "Title")}
            </p:spTree>
          </p:cSld>
          <p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr>
        </p:sldLayout>
        """;

    private static string ContentLayoutXml() =>
        $"""
        <p:sldLayout {Namespaces} type="obj" preserve="1">
          <p:cSld name="Content">
            <p:spTree>
              {GroupHeader}
              {Rectangle(2, "Title bar", 0, 0.5, 0.28, 0.62, PrimaryColor)}
              {Rectangle(3, "Footer rule", Margin, FooterRuleTop, ContentWidth, 0.01, BorderColor)}
              {Placeholder(4, "Title", "type=\"title\"", Box(Margin, TitleTop, ContentWidth, TitleHeight), "Title")}
            </p:spTree>
          </p:cSld>
          <p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr>
        </p:sldLayout>
        """;

    private static string DarkBackground =>
        $"<p:bg><p:bgPr><a:solidFill><a:srgbClr val=\"{InkColor}\"/></a:solidFill><a:effectLst/></p:bgPr></p:bg>";

    public static int Hundredths(double points) => (int)Math.Round(points * 100);

    private static string Box(double left, double top, double width, double height) =>
        $"<a:xfrm><a:off x=\"{Emu(left)}\" y=\"{Emu(top)}\"/><a:ext cx=\"{Emu(width)}\" cy=\"{Emu(height)}\"/></a:xfrm>";

    // A placeholder with the sample text PowerPoint shows when a user adds a slide. Text never shrinks: the planner has measured it.
    private static string Placeholder(int id, string name, string placeholderAttributes, string transform, string sampleText) =>
        $"<p:sp><p:nvSpPr><p:cNvPr id=\"{id}\" name=\"{name}\"/><p:cNvSpPr><a:spLocks noGrp=\"1\"/></p:cNvSpPr><p:nvPr><p:ph {placeholderAttributes}/></p:nvPr></p:nvSpPr>"
        + $"<p:spPr>{transform}</p:spPr>"
        + $"<p:txBody><a:bodyPr><a:noAutofit/></a:bodyPr><a:lstStyle/><a:p><a:r><a:rPr lang=\"en-US\"/><a:t>{sampleText}</a:t></a:r></a:p></p:txBody></p:sp>";

    private static string Rectangle(int id, string name, double left, double top, double width, double height, string color) =>
        $"<p:sp><p:nvSpPr><p:cNvPr id=\"{id}\" name=\"{name}\"/><p:cNvSpPr/><p:nvPr userDrawn=\"1\"/></p:nvSpPr>"
        + $"<p:spPr>{Box(left, top, width, height)}<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom><a:solidFill><a:srgbClr val=\"{color}\"/></a:solidFill><a:ln><a:noFill/></a:ln></p:spPr>"
        + "<p:txBody><a:bodyPr/><a:lstStyle/><a:p><a:endParaRPr lang=\"en-US\"/></a:p></p:txBody></p:sp>";
}
