using System.Globalization;
using System.Text;
using ReqMapper.Agents.Presentation.Fitting;
using ReqMapper.Agents.Presentation.Planning;

namespace ReqMapper.Agents.Presentation.Rendering;

/// <summary>How a paragraph looks: its font size in points, colour, weight and alignment ("l", "ctr" or "r").</summary>
internal sealed record TextStyle(double Size, string Color, bool Bold = false, bool Italic = false, string Align = "l");

/// <summary>
/// Writes the XML of the shapes on one slide. Every text goes through <see cref="Escape"/>; every size comes from
/// <see cref="DeckTheme"/>; every text body is <c>noAutofit</c> because the planner and the composers have measured the text.
/// </summary>
internal sealed class SlideXml
{
    private readonly StringBuilder _shapes = new();
    private int _nextId = 2;

    /// <summary>The complete slide XML.</summary>
    public string Build() =>
        $"<p:sld {DeckTheme.Namespaces}><p:cSld><p:spTree>{DeckTheme.GroupHeader}{_shapes}</p:spTree></p:cSld><p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr></p:sld>";

    public int NextId() => _nextId++;

    public void AddRaw(string shapeXml) => Append(shapeXml);

    private void Append(string shapeXml) => _shapes.Append(shapeXml);

    /// <summary>A title placeholder ("title" or "ctrTitle") with its own box; the text sits at <paramref name="anchor"/> ("t", "ctr" or "b") in it.</summary>
    public void AddTitle(string type, string text, TextStyle style, Box box, string anchor = "ctr")
    {
        Append(
            $"<p:sp><p:nvSpPr><p:cNvPr id=\"{NextId()}\" name=\"Title\"/><p:cNvSpPr><a:spLocks noGrp=\"1\"/></p:cNvSpPr><p:nvPr><p:ph type=\"{type}\"/></p:nvPr></p:nvSpPr>"
            + $"<p:spPr>{Transform(box)}</p:spPr>"
            + $"<p:txBody><a:bodyPr wrap=\"square\" anchor=\"{anchor}\"><a:noAutofit/></a:bodyPr><a:lstStyle/><a:p>{Paragraph(text, style)}</a:p></p:txBody></p:sp>");
    }

    /// <summary>A filled rectangle without text.</summary>
    public void AddRectangle(string name, Box box, string fill, string? border = null)
    {
        string line = border is null ? "<a:ln><a:noFill/></a:ln>" : $"<a:ln w=\"12700\"><a:solidFill><a:srgbClr val=\"{border}\"/></a:solidFill></a:ln>";
        Append(
            $"<p:sp><p:nvSpPr><p:cNvPr id=\"{NextId()}\" name=\"{name}\"/><p:cNvSpPr/><p:nvPr/></p:nvSpPr>"
            + $"<p:spPr>{Transform(box)}<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom><a:solidFill><a:srgbClr val=\"{fill}\"/></a:solidFill>{line}</p:spPr>"
            + "<p:txBody><a:bodyPr/><a:lstStyle/><a:p><a:endParaRPr lang=\"en-US\"/></a:p></p:txBody></p:sp>");
    }

    /// <summary>A text box; <paramref name="anchor"/> is "t", "ctr" or "b". Its insets are the ones <see cref="TableFit"/> measures with.</summary>
    public void AddText(string name, Box box, IReadOnlyList<string> paragraphs, TextStyle style, string anchor = "t")
    {
        string body = string.Concat(paragraphs.Select(text => $"<a:p>{Paragraph(text, style)}</a:p>"));
        Append(
            $"<p:sp><p:nvSpPr><p:cNvPr id=\"{NextId()}\" name=\"{name}\"/><p:cNvSpPr txBox=\"1\"/><p:nvPr/></p:nvSpPr>"
            + $"<p:spPr>{Transform(box)}<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom><a:noFill/></p:spPr>"
            + $"<p:txBody><a:bodyPr wrap=\"square\" anchor=\"{anchor}\"><a:noAutofit/></a:bodyPr><a:lstStyle/>{body}</p:txBody></p:sp>");
    }

    /// <summary>
    /// A text box as tall as <paramref name="text"/> is when wrapped to <paramref name="textWidth"/> (the box adds the insets).
    /// </summary>
    /// <returns>The bottom of the box.</returns>
    public double AddBlock(string name, double left, double top, double textWidth, string text, TextStyle style)
    {
        int lines = Math.Max(1, TextMeasure.LineCount(text, style.Size, style.Bold, textWidth));
        double height = TextMeasure.LinesHeight(lines, style.Size) + (2 * TableFit.InsetY);
        AddText(name, new Box(left, top, textWidth + (2 * TableFit.InsetX), height), [text], style);

        return top + height;
    }

    /// <summary>A dashed vertical line, drawn behind the shapes that follow it only if it is added before them.</summary>
    public void AddVerticalLine(string name, double left, double top, double height, string color)
    {
        Append(
            $"<p:cxnSp><p:nvCxnSpPr><p:cNvPr id=\"{NextId()}\" name=\"{name}\"/><p:cNvCxnSpPr/><p:nvPr/></p:nvCxnSpPr>"
            + $"<p:spPr>{Transform(new Box(left, top, 0, height))}<a:prstGeom prst=\"line\"><a:avLst/></a:prstGeom>"
            + $"<a:ln w=\"19050\"><a:solidFill><a:srgbClr val=\"{color}\"/></a:solidFill><a:prstDash val=\"dash\"/></a:ln></p:spPr></p:cxnSp>");
    }

    /// <summary>A table at <paramref name="top"/>, with the measured column widths and row heights.</summary>
    /// <returns>The bottom of the table.</returns>
    public double AddTable(DeckTable table, double top)
    {
        TableLayout layout = table.Layout();
        string grid = string.Concat(layout.ColumnWidths.Select(width => $"<a:gridCol w=\"{DeckTheme.Emu(width)}\"/>"));
        StringBuilder rows = new(TableRow(table.Columns.Select(column => new DeckCell(column.Header)).ToArray(), table, layout.HeaderHeight, header: true, 0));
        string? previousGroup = null;
        for (int index = 0; index < table.Rows.Count; index++)
        {
            IReadOnlyList<DeckCell> cells = table.Rows[index];
            IReadOnlyList<DeckCell> shown = table.GroupFirstColumn && cells[0].Text == previousGroup ? [cells[0] with { Text = string.Empty }, .. cells.Skip(1)] : cells;
            previousGroup = cells[0].Text;
            rows.Append(TableRow(shown, table, layout.RowHeights[index], header: false, index));
        }

        Append(
            $"<p:graphicFrame><p:nvGraphicFramePr><p:cNvPr id=\"{NextId()}\" name=\"Table\"/><p:cNvGraphicFramePr><a:graphicFrameLocks noGrp=\"1\"/></p:cNvGraphicFramePr><p:nvPr/></p:nvGraphicFramePr>"
            + $"<p:xfrm><a:off x=\"{DeckTheme.Emu(DeckTheme.Margin)}\" y=\"{DeckTheme.Emu(top)}\"/><a:ext cx=\"{DeckTheme.Emu(layout.TotalWidth)}\" cy=\"{DeckTheme.Emu(layout.TotalHeight)}\"/></p:xfrm>"
            + $"<a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/table\"><a:tbl><a:tblPr firstRow=\"1\" bandRow=\"1\"/><a:tblGrid>{grid}</a:tblGrid>{rows}</a:tbl></a:graphicData></a:graphic></p:graphicFrame>");

        return top + layout.TotalHeight;
    }

    public static string Escape(string text) =>
        StripInvalidCharacters(text).Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal)
            .Replace("'", "&apos;", StringComparison.Ordinal);

    /// <summary>Removes the characters XML 1.0 cannot hold, so a name with a control character cannot break the file.</summary>
    public static string StripInvalidCharacters(string text) => string.Concat(text.Where(IsXmlCharacter));

    public static string Transform(Box box) =>
        $"<a:xfrm><a:off x=\"{DeckTheme.Emu(box.Left)}\" y=\"{DeckTheme.Emu(box.Top)}\"/><a:ext cx=\"{DeckTheme.Emu(box.Width)}\" cy=\"{DeckTheme.Emu(box.Height)}\"/></a:xfrm>";

    // XML 1.0 allows tab, line feed, carriage return and everything from space up, except the surrogate halves and the two non-characters.
    private static bool IsXmlCharacter(char character) =>
        character is '\t' or '\n' or '\r'
        || (character >= ' ' && character <= '퟿')
        || char.IsSurrogate(character)
        || (character >= '' && character <= '�');

    private static string Paragraph(string text, TextStyle style) =>
        $"<a:pPr algn=\"{style.Align}\"/>{Run(text, style)}";

    private static string Run(string text, TextStyle style)
    {
        string attributes = $" sz=\"{DeckTheme.Hundredths(style.Size)}\"" + (style.Bold ? " b=\"1\"" : string.Empty) + (style.Italic ? " i=\"1\"" : string.Empty);

        return $"<a:r><a:rPr lang=\"en-US\"{attributes} dirty=\"0\"><a:solidFill><a:srgbClr val=\"{style.Color}\"/></a:solidFill></a:rPr><a:t>{Escape(text)}</a:t></a:r>";
    }

    private static string TableRow(IReadOnlyList<DeckCell> cells, DeckTable table, double height, bool header, int index)
    {
        StringBuilder row = new(string.Create(CultureInfo.InvariantCulture, $"<a:tr h=\"{DeckTheme.Emu(height)}\">"));
        for (int column = 0; column < cells.Count; column++)
        {
            row.Append(TableCell(cells[column], table.Columns[column].Numeric, table.FontSize, header, index));
        }

        return row.Append("</a:tr>").ToString();
    }

    private static string TableCell(DeckCell cell, bool numeric, double size, bool header, int index)
    {
        bool gap = !header && cell.Tone == CellTone.Gap;
        string color = header ? DeckTheme.OnDarkColor : gap ? DeckTheme.GapColor : DeckTheme.TextColor;
        string fill = header ? DeckTheme.PrimaryDeepColor : gap ? DeckTheme.GapSurfaceColor : index % 2 == 1 ? DeckTheme.BackgroundColor : DeckTheme.SurfaceColor;
        TextStyle style = new(size, color, Bold: header, Align: numeric ? "r" : "l");
        string none = "<a:{0} w=\"0\"><a:noFill/></a:{0}>";
        string bottom = $"<a:lnB w=\"12700\"><a:solidFill><a:srgbClr val=\"{DeckTheme.BorderColor}\"/></a:solidFill></a:lnB>";

        return $"<a:tc><a:txBody><a:bodyPr/><a:lstStyle/><a:p>{Paragraph(cell.Text, style)}</a:p></a:txBody>"
            + $"<a:tcPr marL=\"{DeckTheme.Emu(TableFit.InsetX)}\" marR=\"{DeckTheme.Emu(TableFit.InsetX)}\" marT=\"{DeckTheme.Emu(TableFit.InsetY)}\" marB=\"{DeckTheme.Emu(TableFit.InsetY)}\" anchor=\"ctr\">"
            + $"{string.Format(CultureInfo.InvariantCulture, none, "lnL")}{string.Format(CultureInfo.InvariantCulture, none, "lnR")}{string.Format(CultureInfo.InvariantCulture, none, "lnT")}{bottom}"
            + $"<a:solidFill><a:srgbClr val=\"{fill}\"/></a:solidFill></a:tcPr></a:tc>";
    }
}

/// <summary>A rectangle on the slide, in inches.</summary>
internal readonly record struct Box(double Left, double Top, double Width, double Height)
{
    public double Bottom => Top + Height;
}
