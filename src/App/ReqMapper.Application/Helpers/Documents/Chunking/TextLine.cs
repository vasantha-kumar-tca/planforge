namespace ReqMapper.Application.Helpers.Documents.Chunking;

/// <summary>
/// A line of text with its number in the document. A long line cut in two keeps its number in both pieces.
/// The text is a window onto the extracted string, so cutting a very long line never copies the rest of it.
/// </summary>
internal readonly record struct TextLine(int Number, ReadOnlyMemory<char> Text)
{
    public bool IsBlank => Text.Span.IsWhiteSpace();

    /// <summary>The length of the lines joined with one newline between them.</summary>
    public static int JoinedLength(IReadOnlyList<TextLine> lines, int count)
    {
        int length = 0;
        for (int index = 0; index < count; index++)
        {
            length += lines[index].Text.Length;
        }

        return count == 0 ? 0 : length + count - 1;
    }
}
