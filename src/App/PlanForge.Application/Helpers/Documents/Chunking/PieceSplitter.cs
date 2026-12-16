using PlanForge.Application.Contracts.Models.Documents;

namespace PlanForge.Application.Helpers.Documents.Chunking;

/// <summary>
/// Cuts the first piece off a section that is over the budget. It breaks at the latest blank line
/// that fits, else the latest line end, else (for one line longer than the budget) the latest
/// sentence end, else the latest whitespace, else exactly at the budget. The end of each piece is
/// repeated at the start of the next one (the overlap), as whole lines only.
/// </summary>
internal static class PieceSplitter
{
    /// <summary>
    /// Returns the piece as a draft (null when it holds no new text) and leaves the buffer with the
    /// overlap plus the rest. Every call consumes new text, so calling it in a loop ends.
    /// </summary>
    public static ChunkDraft? TakePiece(ChunkBuffer buffer, ChunkingSettings settings)
    {
        List<TextLine> lines = [.. buffer.Lines];
        int carryCount = buffer.CarryCount;

        (List<TextLine> piece, List<TextLine> rest) = Cut(lines, carryCount, settings.CharacterBudget);
        ChunkDraft? draft = buffer.ToDraft(piece, carryCount);
        buffer.KeepRemainder(OverlapOf(piece, settings.OverlapCharacters), rest);

        return draft;
    }

    private static (List<TextLine> Piece, List<TextLine> Remainder) Cut(List<TextLine> lines, int carryCount, int budget)
    {
        int lastFitting = LastFittingLine(lines, budget);
        if (lastFitting < carryCount)
        {
            return CutInsideLine(lines, carryCount, budget);
        }

        int end = LastBlankLine(lines, carryCount, lastFitting) ?? lastFitting;
        return (lines.GetRange(0, end + 1), lines.GetRange(end + 1, lines.Count - end - 1));
    }

    private static int LastFittingLine(List<TextLine> lines, int budget)
    {
        int length = 0;
        int lastFitting = -1;
        for (int index = 0; index < lines.Count; index++)
        {
            length += lines[index].Text.Length + (index > 0 ? 1 : 0);
            if (length > budget)
            {
                break;
            }

            lastFitting = index;
        }

        return lastFitting;
    }

    // A blank line only counts after some new text, so a piece is never just overlap and blanks.
    private static int? LastBlankLine(List<TextLine> lines, int carryCount, int lastFitting)
    {
        int firstContent = lines.FindIndex(carryCount, line => !line.IsBlank);
        if (firstContent < 0)
        {
            return null;
        }

        for (int index = lastFitting; index > firstContent; index--)
        {
            if (lines[index].IsBlank)
            {
                return index;
            }
        }

        return null;
    }

    private static (List<TextLine> Piece, List<TextLine> Remainder) CutInsideLine(
        List<TextLine> lines, int carryCount, int budget)
    {
        TextLine line = lines[carryCount];
        int room = budget - TextLine.JoinedLength(lines, carryCount) - (carryCount > 0 ? 1 : 0);
        int cut = CutPosition(line.Text.Span, room);

        List<TextLine> piece = lines.GetRange(0, carryCount);
        piece.Add(line with { Text = line.Text[..cut].TrimEnd() });

        List<TextLine> rest = [];
        ReadOnlyMemory<char> remainder = line.Text[cut..].TrimStart();
        if (remainder.Length > 0)
        {
            rest.Add(line with { Text = remainder });
        }

        rest.AddRange(lines.GetRange(carryCount + 1, lines.Count - carryCount - 1));
        return (piece, rest);
    }

    private static int CutPosition(ReadOnlySpan<char> text, int room)
    {
        int limit = Math.Min(room, text.Length);

        for (int index = limit - 1; index >= 0; index--)
        {
            bool endsSentence = text[index] is '.' or '!' or '?'
                && (index + 1 == text.Length || char.IsWhiteSpace(text[index + 1]));
            if (endsSentence)
            {
                return index + 1;
            }
        }

        for (int index = Math.Min(limit, text.Length - 1); index >= 1; index--)
        {
            if (char.IsWhiteSpace(text[index]))
            {
                return index;
            }
        }

        // Never leave half of a surrogate pair, which is not valid text.
        return limit > 1 && char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit;
    }

    private static List<TextLine> OverlapOf(List<TextLine> piece, int overlapCharacters)
    {
        int length = 0;
        int start = piece.Count;
        while (start > 0)
        {
            int added = piece[start - 1].Text.Length + (start < piece.Count ? 1 : 0);
            if (length + added > overlapCharacters)
            {
                break;
            }

            length += added;
            start--;
        }

        return piece.GetRange(start, piece.Count - start);
    }
}
