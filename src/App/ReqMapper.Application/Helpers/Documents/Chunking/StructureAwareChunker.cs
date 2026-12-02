using ReqMapper.Application.Contracts.Models.Documents;

namespace ReqMapper.Application.Helpers.Documents.Chunking;

/// <summary>
/// Cuts a document's lines into chunks that follow its structure, without knowing the file format
/// (the extractor says which lines are headings). Use one instance per document: feed it the
/// extracted parts with <see cref="Add"/> as they arrive, then call <see cref="Finish"/>.
/// <para>
/// A section starts at each heading and at each new page or slide. Small sections are merged until
/// the character budget is reached. A section over the budget is split (see
/// <see cref="PieceSplitter"/>) and its pieces are never merged with other sections. A chunk gets
/// the heading path of its first section and the exact range of its lines. The same input always
/// gives the same chunks. Memory stays near one budget, not one document.
/// </para>
/// </summary>
public sealed class StructureAwareChunker(ChunkingSettings settings)
{
    private readonly HeadingTrail _headings = new();
    private readonly ChunkBuffer _section = new();
    private readonly ChunkBuffer _pending = new();

    private bool _sawPart;
    private int? _pageNumber;
    private int? _slideNumber;
    private bool _newPartStartsSection;

    /// <summary>Takes the next part of the document and returns the chunks that are complete now.</summary>
    public IReadOnlyList<ChunkDraft> Add(ExtractedPart part)
    {
        ArgumentNullException.ThrowIfNull(part);

        List<ChunkDraft> drafts = [];
        NoteLocationOf(part);

        foreach (ExtractedLine line in part.Lines)
        {
            AddLine(line, drafts);
        }

        return drafts;
    }

    /// <summary>Returns the chunks still held back. Call it once, after the last part.</summary>
    public IReadOnlyList<ChunkDraft> Finish()
    {
        List<ChunkDraft> drafts = [];
        CloseSection(drafts);
        FlushPending(drafts);
        return drafts;
    }

    private void NoteLocationOf(ExtractedPart part)
    {
        if (!_sawPart || part.PageNumber != _pageNumber || part.SlideNumber != _slideNumber)
        {
            _newPartStartsSection = true;
        }

        _sawPart = true;
        _pageNumber = part.PageNumber;
        _slideNumber = part.SlideNumber;
    }

    private void AddLine(ExtractedLine line, List<ChunkDraft> drafts)
    {
        bool isHeading = TryReadHeading(line, out int level, out string title);

        if (isHeading || _newPartStartsSection)
        {
            CloseSection(drafts);
            if (isHeading)
            {
                _headings.Enter(level, title);
            }

            _section.Start(_headings.Path, _pageNumber, _slideNumber);
            _newPartStartsSection = false;
        }

        _section.Add(new TextLine(line.Number, (isHeading ? title : line.Text).AsMemory()));
        SplitWhileOverBudget(drafts);
    }

    // The extractor decides what a heading is; text that merely looks like one (a "#" in a code block) is not.
    private static bool TryReadHeading(ExtractedLine line, out int level, out string title)
    {
        title = line.Text.Trim();
        level = line.HeadingLevel ?? 0;
        return level > 0 && title.Length > 0;
    }

    private void SplitWhileOverBudget(List<ChunkDraft> drafts)
    {
        while (_section.JoinedLength > settings.CharacterBudget)
        {
            if (!_section.WasSplit)
            {
                FlushPending(drafts);
            }

            AddIfAny(drafts, PieceSplitter.TakePiece(_section, settings));
        }
    }

    private void CloseSection(List<ChunkDraft> drafts)
    {
        if (!_section.HasNewLines)
        {
            _section.Clear();
            return;
        }

        if (_section.WasSplit)
        {
            AddIfAny(drafts, _section.ToDraft());
        }
        else
        {
            MergeIntoPending(drafts);
        }

        _section.Clear();
    }

    private void MergeIntoPending(List<ChunkDraft> drafts)
    {
        if (_pending.IsBlank)
        {
            _pending.TakeFrom(_section);
        }
        else if (_pending.JoinedLength + 1 + _section.JoinedLength <= settings.CharacterBudget)
        {
            _pending.Append(_section);
        }
        else
        {
            FlushPending(drafts);
            _pending.TakeFrom(_section);
        }
    }

    private void FlushPending(List<ChunkDraft> drafts)
    {
        AddIfAny(drafts, _pending.ToDraft());
        _pending.Clear();
    }

    private static void AddIfAny(List<ChunkDraft> drafts, ChunkDraft? draft)
    {
        if (draft is not null)
        {
            drafts.Add(draft);
        }
    }
}
