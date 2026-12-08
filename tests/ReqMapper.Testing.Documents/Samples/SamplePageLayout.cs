using System.Globalization;

namespace ReqMapper.Testing.Documents.Samples;

/// <summary>
/// Turns the source of a sample (a small Markdown subset, see ADR 0049) into pages of lines: <c>#</c> and <c>##</c> headings,
/// paragraphs, <c>-</c> lists, <c>&lt;!-- page --&gt;</c> breaks and a <c>&lt;!-- catalogue: file.csv --&gt;</c> line that expands
/// a CSV file into service sheets, two to a page. Text that does not fit a page flows onto the next one.
/// </summary>
internal sealed class SamplePageLayout
{
    private const string PageBreak = "<!-- page -->";
    private const string CataloguePrefix = "<!-- catalogue:";
    private const string CommentSuffix = "-->";
    private const double BodySize = 12;
    private const double HeadingSize = 16;
    private const double SubheadingSize = 13;
    private const double PageCapacity = 720;
    private const int WrapColumns = 80;
    private const int ServicesPerPage = 2;
    private const int HeadingMarkerLength = 2;
    private const int SubheadingMarkerLength = 3;
    private const string ListIndent = "  ";

    private readonly List<List<SampleLine>> _pages = [[]];
    private readonly List<string> _paragraph = [];
    private double _used;

    private SamplePageLayout()
    {
    }

    /// <summary>Lays out <paramref name="sourceLines"/>; catalogue files are read from <paramref name="directory"/>.</summary>
    public static IReadOnlyList<IReadOnlyList<SampleLine>> Flow(IEnumerable<string> sourceLines, string directory)
    {
        var layout = new SamplePageLayout();
        foreach (string line in sourceLines)
        {
            layout.Add(line.TrimEnd(), directory);
        }

        layout.EndParagraph();

        return [.. layout._pages.Where(page => page.Count > 0)];
    }

    private void Add(string line, string directory)
    {
        if (line == PageBreak)
        {
            EndParagraph();
            StartPage();
        }
        else if (line.StartsWith(CataloguePrefix, StringComparison.Ordinal))
        {
            EndParagraph();
            AddCatalogue(Path.Combine(directory, line[CataloguePrefix.Length..^CommentSuffix.Length].Trim()));
        }
        else if (line.StartsWith("## ", StringComparison.Ordinal))
        {
            EndParagraph();
            AddLine(new SampleLine(string.Empty, BodySize, false));
            AddLine(new SampleLine(line[SubheadingMarkerLength..], SubheadingSize, true));
        }
        else if (line.StartsWith("# ", StringComparison.Ordinal))
        {
            EndParagraph();
            AddLine(new SampleLine(line[HeadingMarkerLength..], HeadingSize, true));
        }
        else if (line.StartsWith("- ", StringComparison.Ordinal))
        {
            EndParagraph();
            AddWrapped(line, ListIndent);
        }
        else if (line.Length == 0)
        {
            EndParagraph();
            AddLine(new SampleLine(string.Empty, BodySize, false));
        }
        else
        {
            _paragraph.Add(line);
        }
    }

    private void EndParagraph()
    {
        if (_paragraph.Count > 0)
        {
            AddWrapped(string.Join(' ', _paragraph), string.Empty);
            _paragraph.Clear();
        }
    }

    private void AddCatalogue(string csvPath)
    {
        string[] rows = File.ReadAllLines(csvPath);
        string[] columns = rows[0].Split(',');
        StartPage();
        for (int index = 1; index < rows.Length; index++)
        {
            string[] fields = rows[index].Split(',');
            if (fields.Length != columns.Length)
            {
                throw new InvalidDataException($"{Path.GetFileName(csvPath)} row {index + 1} has {fields.Length} fields, expected {columns.Length}; fields must not contain commas.");
            }

            if (index > 1 && (index - 1) % ServicesPerPage == 0)
            {
                StartPage();
            }

            AddLine(new SampleLine($"{fields[0]}  {fields[1]}", SubheadingSize, true));
            for (int column = 2; column < columns.Length; column++)
            {
                AddWrapped(string.Create(CultureInfo.InvariantCulture, $"{columns[column]}: {fields[column]}"), ListIndent);
            }

            AddLine(new SampleLine(string.Empty, BodySize, false));
        }
    }

    private void AddWrapped(string text, string continuationIndent)
    {
        string current = string.Empty;
        foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (current.Length > 0 && current.Length + 1 + word.Length > WrapColumns)
            {
                AddLine(new SampleLine(current, BodySize, false));
                current = continuationIndent + word;
            }
            else
            {
                current = current.Length == 0 ? word : $"{current} {word}";
            }
        }

        AddLine(new SampleLine(current, BodySize, false));
    }

    private void AddLine(SampleLine line)
    {
        if (_used + line.Height > PageCapacity)
        {
            StartPage();
        }

        // A blank line at the top of a page only wastes space.
        if (line.Text.Length == 0 && _pages[^1].Count == 0)
        {
            return;
        }

        _pages[^1].Add(line);
        _used += line.Height;
    }

    private void StartPage()
    {
        if (_pages[^1].Count > 0)
        {
            _pages.Add([]);
            _used = 0;
        }
    }
}
