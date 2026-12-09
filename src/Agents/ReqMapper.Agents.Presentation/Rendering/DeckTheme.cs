using DocumentFormat.OpenXml.Packaging;
using Dml = DocumentFormat.OpenXml.Drawing;
using Pml = DocumentFormat.OpenXml.Presentation;

namespace ReqMapper.Agents.Presentation.Rendering;

/// <summary>The three layouts a deck uses, once they are in the presentation.</summary>
/// <param name="Title">The opening slide: title and subtitle.</param>
/// <param name="TitleAndBody">A title and a text area.</param>
/// <param name="TitleAndTable">A title and a short text above a table.</param>
internal sealed record DeckLayouts(SlideLayoutPart Title, SlideLayoutPart TitleAndBody, SlideLayoutPart TitleAndTable);

/// <summary>
/// The look of every deck, built in code (ADR 0051): 16:9, the design system's colours, Source Sans 3, a "ReqMapper" wordmark and the
/// slide number in the footer. Every value is a named constant here, so a pull request shows each change to the look as text. The
/// font is named, not embedded: a machine without it shows a substitute sans-serif font.
/// </summary>
internal static class DeckTheme
{
    // Colours: the tokens of src/web/src/styles.scss (light theme), without the leading #.
    public const string TextColor = "1A1530";
    public const string MutedColor = "57536B";
    public const string PrimaryColor = "7C3AED";
    public const string PrimaryHoverColor = "6D28D9";
    public const string SurfaceColor = "FFFFFF";
    public const string BackgroundColor = "F5F3FF";
    public const string BorderColor = "E6E3F2";
    public const string BorderStrongColor = "77718C";
    public const string GapColor = "9A3412";
    public const string GapSurfaceColor = "FFEDD5";

    public const string FontName = "Source Sans 3";
    public const string Wordmark = "ReqMapper";

    // Sizes in hundredths of a point.
    public const int TitleSize = 2800;
    public const int OpeningTitleSize = 4000;
    public const int SubtitleSize = 2000;
    public const int BodySize = 1800;
    public const int SmallBodySize = 1600;
    public const int TableSize = 1200;
    public const int RoomyTableSize = 1400;
    public const int FooterSize = 1000;

    // Geometry in inches; the slide is 13.333 x 7.5 (16:9).
    public const double SlideWidth = 13.333;
    public const double SlideHeight = 7.5;
    public const double Margin = 0.6;
    public const double ContentWidth = 12.1;
    public const double TitleTop = 0.45;
    public const double TitleHeight = 0.8;
    public const double RuleTop = 1.3;
    public const double ContentTop = 1.55;
    public const double FooterTop = 7.0;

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

        SlideLayoutPart title = AddLayout(master, TitleLayoutXml());
        SlideLayoutPart titleAndBody = AddLayout(master, TitleAndBodyLayoutXml());
        SlideLayoutPart titleAndTable = AddLayout(master, TitleAndTableLayoutXml());
        master.SlideMaster = new Pml.SlideMaster(MasterXml(master.GetIdOfPart(title), master.GetIdOfPart(titleAndBody), master.GetIdOfPart(titleAndTable)));

        return new DeckLayouts(title, titleAndBody, titleAndTable);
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
              <a:accent2><a:srgbClr val="{PrimaryHoverColor}"/></a:accent2>
              <a:accent3><a:srgbClr val="{GapColor}"/></a:accent3>
              <a:accent4><a:srgbClr val="{BorderStrongColor}"/></a:accent4>
              <a:accent5><a:srgbClr val="{BorderColor}"/></a:accent5>
              <a:accent6><a:srgbClr val="{MutedColor}"/></a:accent6>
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

    private static string MasterXml(string titleLayoutId, string bodyLayoutId, string tableLayoutId) =>
        $"""
        <p:sldMaster {Namespaces}>
          <p:cSld>
            <p:bg><p:bgPr><a:solidFill><a:schemeClr val="bg1"/></a:solidFill><a:effectLst/></p:bgPr></p:bg>
            <p:spTree>
              {GroupHeader}
              {Placeholder(2, "Title", "type=\"title\"", TitleBox(), "<a:bodyPr anchor=\"b\"><a:normAutofit/></a:bodyPr>", "Title")}
              {Placeholder(3, "Text", "type=\"body\" idx=\"1\"", Box(Margin, ContentTop, ContentWidth, 5.2), "<a:bodyPr><a:normAutofit/></a:bodyPr>", "Text")}
              {FooterText(4, "Wordmark", Margin, 3.0, "<a:p><a:r><a:rPr lang=\"en-US\" sz=\"" + FooterSize + "\"><a:solidFill><a:schemeClr val=\"tx2\"/></a:solidFill></a:rPr><a:t>" + Wordmark + "</a:t></a:r></a:p>")}
              {FooterText(5, "Slide number", SlideWidth - Margin - 1.0, 1.0, "<a:p><a:pPr algn=\"r\"/><a:fld id=\"{B6F15528-21DE-4FAA-801E-634DDDAF4B2B}\" type=\"slidenum\"><a:rPr lang=\"en-US\" sz=\"" + FooterSize + "\"><a:solidFill><a:schemeClr val=\"tx2\"/></a:solidFill></a:rPr><a:t>‹#›</a:t></a:fld></a:p>")}
            </p:spTree>
          </p:cSld>
          <p:clrMap bg1="lt1" tx1="dk1" bg2="lt2" tx2="dk2" accent1="accent1" accent2="accent2" accent3="accent3" accent4="accent4" accent5="accent5" accent6="accent6" hlink="hlink" folHlink="folHlink"/>
          <p:sldLayoutIdLst>
            <p:sldLayoutId id="2147483649" r:id="{titleLayoutId}"/>
            <p:sldLayoutId id="2147483650" r:id="{bodyLayoutId}"/>
            <p:sldLayoutId id="2147483651" r:id="{tableLayoutId}"/>
          </p:sldLayoutIdLst>
          <p:txStyles>
            <p:titleStyle>
              <a:lvl1pPr algn="l"><a:lnSpc><a:spcPct val="90000"/></a:lnSpc><a:spcBef><a:spcPct val="0"/></a:spcBef><a:buNone/><a:defRPr sz="{TitleSize}" b="1"><a:solidFill><a:schemeClr val="tx1"/></a:solidFill><a:latin typeface="+mj-lt"/></a:defRPr></a:lvl1pPr>
            </p:titleStyle>
            <p:bodyStyle>
              <a:lvl1pPr marL="0" indent="0" algn="l"><a:lnSpc><a:spcPct val="100000"/></a:lnSpc><a:spcBef><a:spcPts val="600"/></a:spcBef><a:buNone/><a:defRPr sz="{BodySize}"><a:solidFill><a:schemeClr val="tx1"/></a:solidFill><a:latin typeface="+mn-lt"/></a:defRPr></a:lvl1pPr>
            </p:bodyStyle>
            <p:otherStyle>
              <a:defPPr><a:defRPr lang="en-US"/></a:defPPr>
              <a:lvl1pPr marL="0" algn="l"><a:defRPr sz="{BodySize}"><a:solidFill><a:schemeClr val="tx1"/></a:solidFill><a:latin typeface="+mn-lt"/></a:defRPr></a:lvl1pPr>
            </p:otherStyle>
          </p:txStyles>
        </p:sldMaster>
        """;

    private static string TitleLayoutXml() =>
        $"""
        <p:sldLayout {Namespaces} type="title" preserve="1">
          <p:cSld name="Title">
            <p:spTree>
              {GroupHeader}
              {Placeholder(2, "Title", "type=\"ctrTitle\"", Box(0.9, 2.2, 11.5, 1.4), "<a:bodyPr anchor=\"b\"><a:normAutofit/></a:bodyPr>", "Title", "sz=\"" + OpeningTitleSize + "\"")}
              {AccentRule(3, 0.9, 3.7, 1.5)}
              {Placeholder(4, "Subtitle", "type=\"subTitle\" idx=\"1\"", Box(0.9, 3.9, 11.5, 0.7), "<a:bodyPr><a:normAutofit/></a:bodyPr>", "Subtitle", "sz=\"" + SubtitleSize + "\"", MutedFill)}
            </p:spTree>
          </p:cSld>
          <p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr>
        </p:sldLayout>
        """;

    private static string TitleAndBodyLayoutXml() =>
        $"""
        <p:sldLayout {Namespaces} type="obj" preserve="1">
          <p:cSld name="Title and body">
            <p:spTree>
              {GroupHeader}
              {Placeholder(2, "Title", "type=\"title\"", TitleBox(), "<a:bodyPr anchor=\"b\"><a:normAutofit/></a:bodyPr>", "Title")}
              {AccentRule(3, Margin, RuleTop, ContentWidth)}
              {Placeholder(4, "Text", "type=\"body\" idx=\"1\"", Box(Margin, ContentTop, ContentWidth, 5.2), "<a:bodyPr><a:normAutofit/></a:bodyPr>", "Text")}
            </p:spTree>
          </p:cSld>
          <p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr>
        </p:sldLayout>
        """;

    private static string TitleAndTableLayoutXml() =>
        $"""
        <p:sldLayout {Namespaces} type="obj" preserve="1">
          <p:cSld name="Title and table">
            <p:spTree>
              {GroupHeader}
              {Placeholder(2, "Title", "type=\"title\"", TitleBox(), "<a:bodyPr anchor=\"b\"><a:normAutofit/></a:bodyPr>", "Title")}
              {AccentRule(3, Margin, RuleTop, ContentWidth)}
              {Placeholder(4, "Text", "type=\"body\" idx=\"1\"", Box(Margin, ContentTop, ContentWidth, 0.8), "<a:bodyPr><a:normAutofit/></a:bodyPr>", "Text", "sz=\"" + SmallBodySize + "\"")}
            </p:spTree>
          </p:cSld>
          <p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr>
        </p:sldLayout>
        """;

    private const string MutedFill = "<a:solidFill><a:schemeClr val=\"tx2\"/></a:solidFill>";

    private static string TitleBox() => Box(Margin, TitleTop, ContentWidth, TitleHeight);

    private static string Box(double left, double top, double width, double height) =>
        $"<a:xfrm><a:off x=\"{Emu(left)}\" y=\"{Emu(top)}\"/><a:ext cx=\"{Emu(width)}\" cy=\"{Emu(height)}\"/></a:xfrm>";

    // A placeholder with the sample text PowerPoint shows when a user adds a slide. A run-level default (size, colour) goes in the list style.
    private static string Placeholder(int id, string name, string placeholderAttributes, string transform, string bodyProperties, string sampleText, string runAttributes = "", string runFill = "") =>
        $"<p:sp><p:nvSpPr><p:cNvPr id=\"{id}\" name=\"{name}\"/><p:cNvSpPr><a:spLocks noGrp=\"1\"/></p:cNvSpPr><p:nvPr><p:ph {placeholderAttributes}/></p:nvPr></p:nvSpPr>"
        + $"<p:spPr>{transform}</p:spPr>"
        + $"<p:txBody>{bodyProperties}<a:lstStyle>{(runAttributes.Length + runFill.Length > 0 ? $"<a:lvl1pPr><a:defRPr {runAttributes}>{runFill}</a:defRPr></a:lvl1pPr>" : string.Empty)}</a:lstStyle>"
        + $"<a:p><a:r><a:rPr lang=\"en-US\"/><a:t>{sampleText}</a:t></a:r></a:p></p:txBody></p:sp>";

    private static string AccentRule(int id, double left, double top, double width) =>
        $"<p:sp><p:nvSpPr><p:cNvPr id=\"{id}\" name=\"Accent rule\"/><p:cNvSpPr/><p:nvPr userDrawn=\"1\"/></p:nvSpPr>"
        + $"<p:spPr>{Box(left, top, width, 0.04)}<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom><a:solidFill><a:schemeClr val=\"accent1\"/></a:solidFill><a:ln><a:noFill/></a:ln></p:spPr>"
        + "<p:txBody><a:bodyPr/><a:lstStyle/><a:p><a:endParaRPr lang=\"en-US\"/></a:p></p:txBody></p:sp>";

    private static string FooterText(int id, string name, double left, double width, string paragraph) =>
        $"<p:sp><p:nvSpPr><p:cNvPr id=\"{id}\" name=\"{name}\"/><p:cNvSpPr txBox=\"1\"/><p:nvPr userDrawn=\"1\"/></p:nvSpPr>"
        + $"<p:spPr>{Box(left, FooterTop, width, 0.3)}<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom><a:noFill/></p:spPr>"
        + $"<p:txBody><a:bodyPr wrap=\"square\" lIns=\"0\" rIns=\"0\" anchor=\"ctr\"/><a:lstStyle/>{paragraph}</p:txBody></p:sp>";
}
