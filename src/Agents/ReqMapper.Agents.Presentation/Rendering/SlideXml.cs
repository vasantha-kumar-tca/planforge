using System.Globalization;
using System.Text;
using ReqMapper.Agents.Presentation.Planning;

namespace ReqMapper.Agents.Presentation.Rendering;

/// <summary>Writes the XML of the shapes on one slide. Every text goes through <see cref="Escape"/>; every size comes from <see cref="DeckTheme"/>.</summary>
internal sealed class SlideXml
{
    private const int TitleMaxLength = 70;
    private const int CellMaxLength = 70;
    private const int RoomyCellMaxLength = 220;
    private const int MinimumColumnWeight = 6;
    private const int MaximumColumnWeight = 40;
    private const double TableRowHeight = 0.32;
    private const double RoomyTableRowHeight = 1.1;
    private const double TileHeight = 1.1;
    private const double TileGap = 0.2;
    private const double LineHeight = 0.45;
    private const double TextHeight = 0.9;
    private const string Ellipsis = "…";

    private readonly StringBuilder _shapes = new();
    private int _nextId = 2;

    /// <summary>The complete slide XML.</summary>
    public string Build() =>
        $"<p:sld {DeckTheme.Namespaces}><p:cSld><p:spTree>{DeckTheme.GroupHeader}{_shapes}</p:spTree></p:cSld><p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr></p:sld>";

    public void AddTitle(string text, bool opening)
    {
        string type = opening ? "ctrTitle" : "title";
        _shapes.Append(Placeholder(type, string.Empty, "Title", Run(Clip(text, TitleMaxLength), null, null, false)));
    }

    public void AddSubtitle(string text) =>
        _shapes.Append(Placeholder("subTitle", " idx=\"1\"", "Subtitle", Run(text, null, null, false)));

    /// <summary>The narrative text under the title, in the body placeholder.</summary>
    public void AddText(string text, double top, double height = TextHeight)
    {
        _shapes.Append(Placeholder(
            "body",
            " idx=\"1\"",
            "Text",
            Run(text, DeckTheme.SmallBodySize, DeckTheme.TextColor, false),
            DeckTheme.Margin,
            top,
            DeckTheme.ContentWidth,
            height));
    }

    /// <summary>The narrative summary on the opening slide, a text box under the subtitle.</summary>
    public void AddOpeningSummary(string text) =>
        AddTextBox("Summary", DeckTheme.SmallBodySize, DeckTheme.TextColor, [text], 0.9, 4.9, 11.5, 1.6, bulleted: false);

    public double AddFigures(IReadOnlyList<DeckFigure> figures, double top)
    {
        double width = (DeckTheme.ContentWidth - (TileGap * (figures.Count - 1))) / figures.Count;
        for (int index = 0; index < figures.Count; index++)
        {
            double left = DeckTheme.Margin + (index * (width + TileGap));
            _shapes.Append(Tile(figures[index], left, top, width));
        }

        return top + TileHeight + 0.2;
    }

    public double AddLines(IReadOnlyList<string> lines, double top)
    {
        double height = lines.Count * LineHeight;
        AddTextBox("Lines", DeckTheme.SmallBodySize, DeckTheme.TextColor, lines, DeckTheme.Margin, top, DeckTheme.ContentWidth, height, bulleted: true);

        return top + height + 0.1;
    }

    public double AddTable(DeckTable table, double top)
    {
        double rowHeight = table.Roomy ? RoomyTableRowHeight : TableRowHeight;
        int size = table.Roomy ? DeckTheme.RoomyTableSize : DeckTheme.TableSize;
        int maxLength = table.Roomy ? RoomyCellMaxLength : CellMaxLength;
        double[] widths = ColumnWidths(table);

        StringBuilder grid = new();
        foreach (double width in widths)
        {
            grid.Append(CultureInfo.InvariantCulture, $"<a:gridCol w=\"{DeckTheme.Emu(width)}\"/>");
        }

        StringBuilder rows = new();
        rows.Append(TableRow(table.Columns, TableRowHeight, size, maxLength, header: true));
        foreach (IReadOnlyList<string> row in table.Rows)
        {
            rows.Append(TableRow(row, rowHeight, size, maxLength, header: false));
        }

        double height = TableRowHeight + (table.Rows.Count * rowHeight);
        int id = _nextId++;
        _shapes.Append(CultureInfo.InvariantCulture,
            $"<p:graphicFrame><p:nvGraphicFramePr><p:cNvPr id=\"{id}\" name=\"Table\"/><p:cNvGraphicFramePr><a:graphicFrameLocks noGrp=\"1\"/></p:cNvGraphicFramePr><p:nvPr/></p:nvGraphicFramePr>");
        _shapes.Append(CultureInfo.InvariantCulture, $"<p:xfrm><a:off x=\"{DeckTheme.Emu(DeckTheme.Margin)}\" y=\"{DeckTheme.Emu(top)}\"/><a:ext cx=\"{DeckTheme.Emu(DeckTheme.ContentWidth)}\" cy=\"{DeckTheme.Emu(height)}\"/></p:xfrm>");
        _shapes.Append(CultureInfo.InvariantCulture, $"<a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/table\"><a:tbl><a:tblPr firstRow=\"1\"/><a:tblGrid>{grid}</a:tblGrid>{rows}</a:tbl></a:graphicData></a:graphic></p:graphicFrame>");

        return top + height + 0.05;
    }

    public void AddMoreLine(string text, double top) =>
        AddTextBox("More", DeckTheme.TableSize, DeckTheme.MutedColor, [text], DeckTheme.Margin, top, DeckTheme.ContentWidth, 0.3, bulleted: false, italic: true);

    public static string Escape(string text) =>
        StripInvalidCharacters(text).Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal)
            .Replace("'", "&apos;", StringComparison.Ordinal);

    /// <summary>Removes the characters XML 1.0 cannot hold, so a name with a control character cannot break the file.</summary>
    public static string StripInvalidCharacters(string text) => string.Concat(text.Where(IsXmlCharacter));

    // XML 1.0 allows tab, line feed, carriage return and everything from space up, except the surrogate halves and the two non-characters.
    private static bool IsXmlCharacter(char character) =>
        character is '\t' or '\n' or '\r'
        || (character >= ' ' && character <= '퟿')
        || char.IsSurrogate(character)
        || (character >= '' && character <= '�');

    private static string Clip(string text, int maxLength) =>
        text.Length <= maxLength ? text : text[..(maxLength - 1)].TrimEnd() + Ellipsis;

    private static string Run(string text, int? size, string? color, bool bold, bool italic = false)
    {
        string attributes = (size is null ? string.Empty : $" sz=\"{size}\"") + (bold ? " b=\"1\"" : string.Empty) + (italic ? " i=\"1\"" : string.Empty);
        string fill = color is null ? string.Empty : $"<a:solidFill><a:srgbClr val=\"{color}\"/></a:solidFill>";
        string font = color is null ? string.Empty : $"<a:latin typeface=\"{DeckTheme.FontName}\"/>";

        return $"<a:r><a:rPr lang=\"en-US\"{attributes} dirty=\"0\">{fill}{font}</a:rPr><a:t>{Escape(text)}</a:t></a:r>";
    }

    private string Placeholder(string type, string index, string name, string run, double? left = null, double? top = null, double? width = null, double? height = null)
    {
        int id = _nextId++;
        string transform = left is null || top is null || width is null || height is null
            ? "<p:spPr/>"
            : $"<p:spPr><a:xfrm><a:off x=\"{DeckTheme.Emu(left.Value)}\" y=\"{DeckTheme.Emu(top.Value)}\"/><a:ext cx=\"{DeckTheme.Emu(width.Value)}\" cy=\"{DeckTheme.Emu(height.Value)}\"/></a:xfrm></p:spPr>";

        return $"<p:sp><p:nvSpPr><p:cNvPr id=\"{id}\" name=\"{name}\"/><p:cNvSpPr><a:spLocks noGrp=\"1\"/></p:cNvSpPr><p:nvPr><p:ph type=\"{type}\"{index}/></p:nvPr></p:nvSpPr>{transform}"
            + $"<p:txBody><a:bodyPr/><a:lstStyle/><a:p>{run}</a:p></p:txBody></p:sp>";
    }

    private void AddTextBox(string name, int size, string color, IReadOnlyList<string> paragraphs, double left, double top, double width, double height, bool bulleted, bool italic = false)
    {
        int id = _nextId++;
        string properties = bulleted
            ? "<a:pPr marL=\"285750\" indent=\"-285750\"><a:buFont typeface=\"Arial\"/><a:buChar char=\"&#8226;\"/></a:pPr>"
            : string.Empty;
        StringBuilder body = new();
        foreach (string paragraph in paragraphs)
        {
            body.Append(CultureInfo.InvariantCulture, $"<a:p>{properties}{Run(paragraph, size, color, false, italic)}</a:p>");
        }

        _shapes.Append(CultureInfo.InvariantCulture,
            $"<p:sp><p:nvSpPr><p:cNvPr id=\"{id}\" name=\"{name}\"/><p:cNvSpPr txBox=\"1\"/><p:nvPr/></p:nvSpPr>");
        _shapes.Append(CultureInfo.InvariantCulture, $"<p:spPr><a:xfrm><a:off x=\"{DeckTheme.Emu(left)}\" y=\"{DeckTheme.Emu(top)}\"/><a:ext cx=\"{DeckTheme.Emu(width)}\" cy=\"{DeckTheme.Emu(height)}\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom><a:noFill/></p:spPr>");
        _shapes.Append(CultureInfo.InvariantCulture, $"<p:txBody><a:bodyPr wrap=\"square\" lIns=\"0\" rIns=\"0\"><a:normAutofit/></a:bodyPr><a:lstStyle/>{body}</p:txBody></p:sp>");
    }

    private string Tile(DeckFigure figure, double left, double top, double width)
    {
        int id = _nextId++;

        return $"<p:sp><p:nvSpPr><p:cNvPr id=\"{id}\" name=\"Figure\"/><p:cNvSpPr/><p:nvPr/></p:nvSpPr>"
            + $"<p:spPr><a:xfrm><a:off x=\"{DeckTheme.Emu(left)}\" y=\"{DeckTheme.Emu(top)}\"/><a:ext cx=\"{DeckTheme.Emu(width)}\" cy=\"{DeckTheme.Emu(TileHeight)}\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom>"
            + $"<a:solidFill><a:srgbClr val=\"{DeckTheme.BackgroundColor}\"/></a:solidFill><a:ln w=\"12700\"><a:solidFill><a:srgbClr val=\"{DeckTheme.BorderColor}\"/></a:solidFill></a:ln></p:spPr>"
            + "<p:txBody><a:bodyPr wrap=\"square\" anchor=\"ctr\"><a:normAutofit/></a:bodyPr><a:lstStyle/>"
            + $"<a:p><a:pPr algn=\"ctr\"/>{Run(figure.Value, 2400, DeckTheme.PrimaryColor, true)}</a:p>"
            + $"<a:p><a:pPr algn=\"ctr\"/>{Run(figure.Label, DeckTheme.TableSize, DeckTheme.MutedColor, false)}</a:p></p:txBody></p:sp>";
    }

    private static double[] ColumnWidths(DeckTable table)
    {
        double[] weights = new double[table.Columns.Count];
        for (int column = 0; column < weights.Length; column++)
        {
            int longest = table.Rows.Select(row => row[column].Length).Prepend(table.Columns[column].Length).Max();
            weights[column] = Math.Clamp(longest, MinimumColumnWeight, MaximumColumnWeight);
        }

        double total = weights.Sum();

        return [.. weights.Select(weight => DeckTheme.ContentWidth * weight / total)];
    }

    private static string TableRow(IReadOnlyList<string> cells, double height, int size, int maxLength, bool header)
    {
        StringBuilder row = new(string.Create(CultureInfo.InvariantCulture, $"<a:tr h=\"{DeckTheme.Emu(height)}\">"));
        foreach (string cell in cells)
        {
            row.Append(TableCell(Clip(cell, maxLength), size, header));
        }

        return row.Append("</a:tr>").ToString();
    }

    private static string TableCell(string text, int size, bool header)
    {
        bool gap = !header && text.Contains("Potential gap", StringComparison.Ordinal);
        string color = gap ? DeckTheme.GapColor : DeckTheme.TextColor;
        string fill = header ? DeckTheme.BackgroundColor : gap ? DeckTheme.GapSurfaceColor : DeckTheme.SurfaceColor;
        string border = $"<a:solidFill><a:srgbClr val=\"{DeckTheme.BorderColor}\"/></a:solidFill>";
        string line(string side) => $"<a:{side} w=\"12700\">{border}</a:{side}>";

        return $"<a:tc><a:txBody><a:bodyPr/><a:lstStyle/><a:p>{Run(text, size, color, header)}</a:p></a:txBody>"
            + $"<a:tcPr marL=\"{DeckTheme.Emu(0.08)}\" marR=\"{DeckTheme.Emu(0.08)}\" marT=\"{DeckTheme.Emu(0.03)}\" marB=\"{DeckTheme.Emu(0.03)}\" anchor=\"ctr\">"
            + $"{line("lnL")}{line("lnR")}{line("lnT")}{line("lnB")}<a:solidFill><a:srgbClr val=\"{fill}\"/></a:solidFill></a:tcPr></a:tc>";
    }
}
