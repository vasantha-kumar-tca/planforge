using PlanForge.Domain.Documents;

namespace PlanForge.Application.Helpers.Documents.Chunking;

/// <summary>
/// Lines waiting to become a chunk, with the location of the first section they came from.
/// After a section was split, the first <see cref="CarryCount"/> lines are the overlap repeated
/// from the piece before: they are context, not new text.
/// </summary>
internal sealed class ChunkBuffer
{
    private readonly List<TextLine> _lines = [];
    private readonly List<SectionMark> _marks = [];

    // Kept up to date on every change so the chunker can ask after each line without rescanning the buffer.
    private int _textLength;
    private int _contentLineCount;

    public IReadOnlyList<TextLine> Lines => _lines;

    public bool IsEmpty => _lines.Count == 0;

    public string? HeadingPath { get; private set; }

    public int? PageNumber { get; private set; }

    public int? SlideNumber { get; private set; }

    public int CarryCount { get; private set; }

    /// <summary>True once a piece was cut from this section; its remaining text is never merged with other sections.</summary>
    public bool WasSplit { get; private set; }

    public bool HasNewLines => _lines.Count > CarryCount;

    /// <summary>The length of the lines joined with one newline between them.</summary>
    public int JoinedLength => _lines.Count == 0 ? 0 : _textLength + _lines.Count - 1;

    public bool IsBlank => _contentLineCount == 0;

    public void Start(string? headingPath, int? pageNumber, int? slideNumber)
    {
        Clear();
        BeginAt(headingPath, pageNumber, slideNumber);
        _marks.Add(new SectionMark(0, headingPath, pageNumber, slideNumber));
    }

    private void BeginAt(string? headingPath, int? pageNumber, int? slideNumber)
    {
        HeadingPath = headingPath;
        PageNumber = pageNumber;
        SlideNumber = slideNumber;
    }

    public void Add(TextLine line)
    {
        _lines.Add(line);
        _textLength += line.Text.Length;
        if (!line.IsBlank)
        {
            _contentLineCount++;
        }
    }

    /// <summary>Takes over another buffer's lines and location (this buffer must be empty).</summary>
    public void TakeFrom(ChunkBuffer other)
    {
        Clear();
        BeginAt(other.HeadingPath, other.PageNumber, other.SlideNumber);
        Append(other);
    }

    /// <summary>
    /// Adds another buffer's lines after this buffer's; the location stays that of the first section,
    /// and the other buffer's sections are remembered where they now begin.
    /// </summary>
    public void Append(ChunkBuffer other)
    {
        _marks.AddRange(other._marks.Select(mark => mark with { LineIndex = mark.LineIndex + _lines.Count }));
        _lines.AddRange(other._lines);
        _textLength += other._textLength;
        _contentLineCount += other._contentLineCount;
    }

    /// <summary>After a piece was cut: what is left of the section, starting with the overlap lines.</summary>
    public void KeepRemainder(IReadOnlyList<TextLine> carry, IReadOnlyList<TextLine> rest)
    {
        _lines.Clear();
        _textLength = 0;
        _contentLineCount = 0;
        foreach (TextLine line in carry.Concat(rest))
        {
            Add(line);
        }

        CarryCount = carry.Count;
        WasSplit = true;
    }

    public void Clear()
    {
        _lines.Clear();
        _marks.Clear();
        _textLength = 0;
        _contentLineCount = 0;
        HeadingPath = null;
        PageNumber = null;
        SlideNumber = null;
        CarryCount = 0;
        WasSplit = false;
    }

    public ChunkDraft? ToDraft() => ToDraft(_lines, CarryCount);

    /// <summary>
    /// A chunk of these lines at this buffer's location, without blank lines at either end, or
    /// <see langword="null"/> when there is no new text (only blanks, or only overlap).
    /// </summary>
    public ChunkDraft? ToDraft(IReadOnlyList<TextLine> lines, int carryCount)
    {
        int last = LastContentIndex(lines);
        if (last < carryCount)
        {
            return null;
        }

        int first = FirstContentIndex(lines);
        string text = string.Join('\n', lines.Skip(first).Take(last - first + 1).Select(line => line.Text.ToString()));
        var location = new SourceLocation(HeadingPath, lines[first].Number, lines[last].Number, PageNumber, SlideNumber);

        return new ChunkDraft(text, location, SectionsOf(lines, first, last));
    }

    /// <summary>
    /// The sections that have text between the first and last content line, each with the offset where its
    /// text begins in the joined chunk text and its own range of lines.
    /// </summary>
    private List<ChunkSection> SectionsOf(IReadOnlyList<TextLine> lines, int first, int last)
    {
        List<ChunkSection> sections = [];
        for (int index = 0; index < _marks.Count; index++)
        {
            SectionMark mark = _marks[index];
            int start = Math.Max(mark.LineIndex, first);
            int nextStart = index + 1 < _marks.Count ? _marks[index + 1].LineIndex : lines.Count;
            int end = Math.Min(nextStart - 1, last);
            if (start > end)
            {
                continue;
            }

            int offset = OffsetOfLine(lines, first, start);
            var location = new SourceLocation(mark.HeadingPath, lines[start].Number, lines[end].Number, mark.PageNumber, mark.SlideNumber);
            sections.Add(new ChunkSection(offset, location));
        }

        return sections;
    }

    // Each line before the section adds its length and one newline to the text.
    private static int OffsetOfLine(IReadOnlyList<TextLine> lines, int first, int lineIndex)
    {
        int offset = 0;
        for (int index = first; index < lineIndex; index++)
        {
            offset += lines[index].Text.Length + 1;
        }

        return offset;
    }

    private static int FirstContentIndex(IReadOnlyList<TextLine> lines)
    {
        for (int index = 0; index < lines.Count; index++)
        {
            if (!lines[index].IsBlank)
            {
                return index;
            }
        }

        return lines.Count;
    }

    private static int LastContentIndex(IReadOnlyList<TextLine> lines)
    {
        for (int index = lines.Count - 1; index >= 0; index--)
        {
            if (!lines[index].IsBlank)
            {
                return index;
            }
        }

        return -1;
    }
}
