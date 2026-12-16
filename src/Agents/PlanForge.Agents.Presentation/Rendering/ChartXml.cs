using System.Globalization;
using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PlanForge.Agents.Presentation.Planning;
using Chart = DocumentFormat.OpenXml.Drawing.Charts;

namespace PlanForge.Agents.Presentation.Rendering;

/// <summary>
/// Writes a native, editable bar chart (ADR 0056): the chart part, the embedded workbook behind "Edit Data", and the graphic frame
/// that places the chart on a slide. The plot area has a fixed inner layout, so the slide can draw the ceiling line at a known x.
/// </summary>
internal static class ChartXml
{
    private const string WorkbookContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string SheetName = "Data";
    private const double LabelGap = 0.05;
    private const double RightMargin = 0.65;
    private const double PlotTopShare = 0.1;
    private const double PlotHeightShare = 0.78;
    private const decimal AxisStep = 0.25m;
    private const decimal MinimumAxisMax = 1.25m;
    private const int ChartTextSize = 1200;
    private const int BarGapWidth = 50;

    /// <summary>Adds the chart part to <paramref name="slide"/> and returns the relationship id the graphic frame points at.</summary>
    public static string AddChart(SlidePart slide, DeckChart chart)
    {
        ChartPart part = slide.AddNewPart<ChartPart>();
        EmbeddedPackagePart workbook = part.AddEmbeddedPackagePart(WorkbookContentType);
        using (MemoryStream bytes = new(WorkbookBytes(chart)))
        {
            workbook.FeedData(bytes);
        }

        part.ChartSpace = new Chart.ChartSpace(ChartSpaceXml(chart, part.GetIdOfPart(workbook)));

        return slide.GetIdOfPart(part);
    }

    /// <summary>The graphic frame that shows the chart at <paramref name="frame"/>, with its alternative text.</summary>
    public static string GraphicFrame(int id, string relationshipId, Box frame, string description) =>
        $"<p:graphicFrame><p:nvGraphicFramePr><p:cNvPr id=\"{id}\" name=\"Chart\" descr=\"{SlideXml.Escape(description)}\"/><p:cNvGraphicFramePr/><p:nvPr/></p:nvGraphicFramePr>"
        + $"<p:xfrm><a:off x=\"{DeckTheme.Emu(frame.Left)}\" y=\"{DeckTheme.Emu(frame.Top)}\"/><a:ext cx=\"{DeckTheme.Emu(frame.Width)}\" cy=\"{DeckTheme.Emu(frame.Height)}\"/></p:xfrm>"
        + $"<a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/chart\"><c:chart xmlns:c=\"http://schemas.openxmlformats.org/drawingml/2006/chart\" r:id=\"{relationshipId}\"/></a:graphicData></a:graphic></p:graphicFrame>";

    /// <summary>The largest value on the value axis: for utilisation a fixed 125 % or the next 25 % step above the highest bar; for hours 0 (automatic).</summary>
    public static decimal AxisMax(DeckChart chart)
    {
        if (chart.Kind != ChartKind.Utilisation)
        {
            return 0;
        }

        decimal highest = chart.Bars.Select(bar => bar.Value).DefaultIfEmpty(0).Max();

        return Math.Max(MinimumAxisMax, (Math.Floor(highest / AxisStep) + 1) * AxisStep);
    }

    /// <summary>The x, in inches on the slide, of <paramref name="value"/> on the value axis of a chart drawn in <paramref name="frame"/>.</summary>
    public static double ValueX(Box frame, DeckChart chart, decimal value)
    {
        double left = frame.Left + DeckTheme.ChartLabelWidth + LabelGap;
        double width = frame.Width - DeckTheme.ChartLabelWidth - LabelGap - RightMargin;

        return left + (width * (double)(value / AxisMax(chart)));
    }

    /// <summary>The top and height, in inches on the slide, of the plot area of a chart drawn in <paramref name="frame"/>.</summary>
    public static (double Top, double Height) PlotRange(Box frame) => (frame.Top + (frame.Height * PlotTopShare), frame.Height * PlotHeightShare);

    /// <summary>The alternative text of the chart, written from the same values the chart shows.</summary>
    public static string Description(DeckChart chart) =>
        chart.Kind == ChartKind.Utilisation
            ? $"Bar chart: utilisation for {DeckFormat.Count(chart.Bars.Count, "member", "members")}; {chart.Bars.Count(bar => bar.OverCeiling)} over the {DeckFormat.WholePercent((chart.Ceiling ?? 0) * 100)} ceiling"
            : $"Bar chart: hours of work for {DeckFormat.Count(chart.Bars.Count, "missing skill", "missing skills")}, most hours first";

    private static string Series(DeckChart chart) => chart.Kind == ChartKind.Utilisation ? "Utilisation" : "Hours";

    private static string CategoryHeader(DeckChart chart) => chart.Kind == ChartKind.Utilisation ? "Team member" : "Skill";

    private static string ValueFormat(DeckChart chart) => chart.Kind == ChartKind.Utilisation ? "0%" : "General\" h\"";

    private static string Number(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    private static byte[] WorkbookBytes(DeckChart chart)
    {
        using MemoryStream stream = new();
        using (SpreadsheetDocument document = SpreadsheetDocument.Create(stream, DocumentFormat.OpenXml.SpreadsheetDocumentType.Workbook))
        {
            WorkbookPart workbook = document.AddWorkbookPart();
            WorksheetPart sheet = workbook.AddNewPart<WorksheetPart>();
            SheetData data = new(Row(1, TextCell("A1", CategoryHeader(chart)), TextCell("B1", Series(chart))));
            for (int index = 0; index < chart.Bars.Count; index++)
            {
                int row = index + 2;
                data.Append(Row(row, TextCell($"A{row}", chart.Bars[index].Category), NumberCell($"B{row}", chart.Bars[index].Value)));
            }

            sheet.Worksheet = new Worksheet(data);
            workbook.Workbook = new Workbook(new Sheets(new Sheet { Name = SheetName, SheetId = 1, Id = workbook.GetIdOfPart(sheet) }));
        }

        return stream.ToArray();
    }

    private static Row Row(int index, params Cell[] cells) => new(cells) { RowIndex = (uint)index };

    private static Cell TextCell(string reference, string text) =>
        new(new InlineString(new Text(SlideXml.StripInvalidCharacters(text)))) { CellReference = reference, DataType = CellValues.InlineString };

    private static Cell NumberCell(string reference, decimal value) =>
        new(new CellValue(Number(value))) { CellReference = reference, DataType = CellValues.Number };

    private static string ChartSpaceXml(DeckChart chart, string workbookId)
    {
        int last = chart.Bars.Count + 1;
        StringBuilder categories = new();
        StringBuilder values = new();
        StringBuilder overPoints = new();
        for (int index = 0; index < chart.Bars.Count; index++)
        {
            DeckChartBar bar = chart.Bars[index];
            categories.Append(CultureInfo.InvariantCulture, $"<c:pt idx=\"{index}\"><c:v>{SlideXml.Escape(bar.Category)}</c:v></c:pt>");
            values.Append(CultureInfo.InvariantCulture, $"<c:pt idx=\"{index}\"><c:v>{Number(bar.Value)}</c:v></c:pt>");
            if (bar.OverCeiling)
            {
                overPoints.Append(CultureInfo.InvariantCulture, $"<c:dPt><c:idx val=\"{index}\"/><c:invertIfNegative val=\"0\"/><c:bubble3D val=\"0\"/><c:spPr>{Fill(DeckTheme.OverColor)}</c:spPr></c:dPt>");
            }
        }

        string format = SlideXml.Escape(ValueFormat(chart));
        decimal max = AxisMax(chart);
        string scale = max > 0 ? $"<c:max val=\"{Number(max)}\"/><c:min val=\"0\"/>" : "<c:min val=\"0\"/>";
        string unit = max > 0 ? $"<c:majorUnit val=\"{Number(AxisStep)}\"/>" : string.Empty;
        string text = $"<c:txPr><a:bodyPr/><a:lstStyle/><a:p><a:pPr><a:defRPr sz=\"{ChartTextSize}\">{Fill(DeckTheme.TextColor)}<a:latin typeface=\"+mn-lt\"/></a:defRPr></a:pPr><a:endParaRPr lang=\"en-US\"/></a:p></c:txPr>";
        double labelShare = (DeckTheme.ChartLabelWidth + LabelGap) / DeckTheme.ChartWidth;
        double widthShare = (DeckTheme.ChartWidth - DeckTheme.ChartLabelWidth - LabelGap - RightMargin) / DeckTheme.ChartWidth;

        return $"""
            <c:chartSpace xmlns:c="http://schemas.openxmlformats.org/drawingml/2006/chart" xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
              <c:date1904 val="0"/>
              <c:roundedCorners val="0"/>
              <c:chart>
                <c:autoTitleDeleted val="1"/>
                <c:plotArea>
                  <c:layout><c:manualLayout><c:layoutTarget val="inner"/><c:xMode val="edge"/><c:yMode val="edge"/><c:x val="{Share(labelShare)}"/><c:y val="{Share(PlotTopShare)}"/><c:w val="{Share(widthShare)}"/><c:h val="{Share(PlotHeightShare)}"/></c:manualLayout></c:layout>
                  <c:barChart>
                    <c:barDir val="bar"/><c:grouping val="clustered"/><c:varyColors val="0"/>
                    <c:ser>
                      <c:idx val="0"/><c:order val="0"/>
                      <c:tx><c:strRef><c:f>{SheetName}!$B$1</c:f><c:strCache><c:ptCount val="1"/><c:pt idx="0"><c:v>{Series(chart)}</c:v></c:pt></c:strCache></c:strRef></c:tx>
                      <c:spPr>{Fill(DeckTheme.PrimaryColor)}</c:spPr>
                      <c:invertIfNegative val="0"/>
                      {overPoints}
                      <c:dLbls>
                        <c:numFmt formatCode="{format}" sourceLinked="0"/>
                        <c:spPr>{Fill(DeckTheme.SurfaceColor)}<a:ln><a:noFill/></a:ln></c:spPr>
                        {text}
                        <c:dLblPos val="outEnd"/><c:showLegendKey val="0"/><c:showVal val="1"/><c:showCatName val="0"/><c:showSerName val="0"/><c:showPercent val="0"/><c:showBubbleSize val="0"/>
                      </c:dLbls>
                      <c:cat><c:strRef><c:f>{SheetName}!$A$2:$A${last}</c:f><c:strCache><c:ptCount val="{chart.Bars.Count}"/>{categories}</c:strCache></c:strRef></c:cat>
                      <c:val><c:numRef><c:f>{SheetName}!$B$2:$B${last}</c:f><c:numCache><c:formatCode>{format}</c:formatCode><c:ptCount val="{chart.Bars.Count}"/>{values}</c:numCache></c:numRef></c:val>
                    </c:ser>
                    <c:gapWidth val="{BarGapWidth}"/>
                    <c:axId val="111111111"/><c:axId val="222222222"/>
                  </c:barChart>
                  <c:catAx>
                    <c:axId val="111111111"/><c:scaling><c:orientation val="maxMin"/></c:scaling><c:delete val="0"/><c:axPos val="l"/>
                    <c:numFmt formatCode="General" sourceLinked="0"/><c:majorTickMark val="none"/><c:minorTickMark val="none"/><c:tickLblPos val="nextTo"/>
                    <c:spPr><a:ln w="12700">{Fill(DeckTheme.BorderStrongColor)}</a:ln></c:spPr>
                    {text}
                    <c:crossAx val="222222222"/><c:crosses val="autoZero"/><c:auto val="1"/><c:lblAlgn val="ctr"/><c:lblOffset val="100"/><c:tickLblSkip val="1"/><c:noMultiLvlLbl val="0"/>
                  </c:catAx>
                  <c:valAx>
                    <c:axId val="222222222"/><c:scaling><c:orientation val="minMax"/>{scale}</c:scaling><c:delete val="0"/><c:axPos val="b"/>
                    <c:majorGridlines><c:spPr><a:ln w="6350">{Fill(DeckTheme.BorderColor)}</a:ln></c:spPr></c:majorGridlines>
                    <c:numFmt formatCode="{format}" sourceLinked="0"/><c:majorTickMark val="none"/><c:minorTickMark val="none"/><c:tickLblPos val="nextTo"/>
                    <c:spPr><a:ln><a:noFill/></a:ln></c:spPr>
                    {text}
                    <c:crossAx val="111111111"/><c:crosses val="max"/><c:crossBetween val="between"/>{unit}
                  </c:valAx>
                  <c:spPr><a:noFill/><a:ln><a:noFill/></a:ln></c:spPr>
                </c:plotArea>
                <c:plotVisOnly val="1"/><c:dispBlanksAs val="gap"/>
              </c:chart>
              <c:spPr><a:noFill/><a:ln><a:noFill/></a:ln></c:spPr>
              {text}
              <c:externalData r:id="{workbookId}"><c:autoUpdate val="0"/></c:externalData>
            </c:chartSpace>
            """;
    }

    private static string Fill(string color) => $"<a:solidFill><a:srgbClr val=\"{color}\"/></a:solidFill>";

    private static string Share(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);
}
