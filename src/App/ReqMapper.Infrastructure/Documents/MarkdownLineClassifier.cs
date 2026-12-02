using ReqMapper.Application.Contracts.Models.Documents;

namespace ReqMapper.Infrastructure.Documents;

/// <summary>
/// Decides, line by line, which Markdown lines are headings. It remembers whether the current line
/// is inside a fenced code block, so a <c>#</c> in code is not a heading. Use one instance per document.
/// </summary>
internal sealed class MarkdownLineClassifier
{
    private const int MaxIndent = 3;
    private const int MaxHeadingLevel = 6;
    private const int MinFenceLength = 3;
    private const char Hash = '#';
    private const char Backtick = '`';
    private const char Tilde = '~';

    private char _openFence;
    private int _openFenceLength;

    public ExtractedLine Classify(int number, string rawLine)
    {
        ArgumentNullException.ThrowIfNull(rawLine);

        if (IsCode(rawLine))
        {
            return new ExtractedLine(number, rawLine, HeadingLevel: null);
        }

        return TryReadHeading(rawLine, out int level, out string title)
            ? new ExtractedLine(number, title, level)
            : new ExtractedLine(number, rawLine, HeadingLevel: null);
    }

    // The fence lines themselves count as code.
    private bool IsCode(string line)
    {
        ReadOnlySpan<char> text = TrimIndent(line, out bool indentAllowed);
        char mark = indentAllowed && !text.IsEmpty ? text[0] : default;
        int fenceLength = mark is Backtick or Tilde ? CountRun(text, mark) : 0;

        if (_openFence == default)
        {
            return TryOpenFence(text, mark, fenceLength);
        }

        // A closing fence uses the same character, is at least as long as the opening one, and has nothing after it.
        bool closes = mark == _openFence && fenceLength >= _openFenceLength && text[fenceLength..].Trim().IsEmpty;
        if (closes)
        {
            _openFence = default;
        }

        return true;
    }

    private bool TryOpenFence(ReadOnlySpan<char> text, char mark, int fenceLength)
    {
        if (fenceLength < MinFenceLength)
        {
            return false;
        }

        // A backtick fence's info string cannot contain a backtick, or the line is inline code.
        if (mark == Backtick && text[fenceLength..].Contains(Backtick))
        {
            return false;
        }

        _openFence = mark;
        _openFenceLength = fenceLength;
        return true;
    }

    private static bool TryReadHeading(string line, out int level, out string title)
    {
        level = 0;
        title = string.Empty;

        ReadOnlySpan<char> text = TrimIndent(line, out bool indentAllowed);
        if (!indentAllowed)
        {
            return false;
        }

        level = CountRun(text, Hash);
        if (level is 0 or > MaxHeadingLevel)
        {
            return false;
        }

        ReadOnlySpan<char> afterMarks = text[level..];
        if (!afterMarks.IsEmpty && afterMarks[0] is not (' ' or '\t'))
        {
            return false;
        }

        title = WithoutClosingMarks(afterMarks.Trim()).ToString();
        return true;
    }

    // "## Title ##" is the same heading as "## Title"; "C#" keeps its hash because no space precedes it.
    private static ReadOnlySpan<char> WithoutClosingMarks(ReadOnlySpan<char> title)
    {
        ReadOnlySpan<char> withoutHashes = title.TrimEnd(Hash);
        if (withoutHashes.IsEmpty)
        {
            return withoutHashes;
        }

        bool hashesAreSeparated = withoutHashes.Length < title.Length && withoutHashes[^1] is ' ' or '\t';
        return hashesAreSeparated ? withoutHashes.TrimEnd() : title;
    }

    // Markdown allows up to three spaces before a heading or a fence; four or more is an indented code block.
    private static ReadOnlySpan<char> TrimIndent(string line, out bool indentAllowed)
    {
        ReadOnlySpan<char> text = line.AsSpan().TrimStart(' ');
        indentAllowed = line.Length - text.Length <= MaxIndent;
        return text;
    }

    private static int CountRun(ReadOnlySpan<char> text, char mark)
    {
        int count = 0;
        while (count < text.Length && text[count] == mark)
        {
            count++;
        }

        return count;
    }
}
