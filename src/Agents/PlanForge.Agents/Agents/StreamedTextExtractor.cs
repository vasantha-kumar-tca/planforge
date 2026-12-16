using System.Globalization;
using System.Text;

namespace PlanForge.Agents.Agents;

/// <summary>One watched string of the answer, as written so far.</summary>
/// <param name="Number">The line number, from 1, in the order the strings start in the answer.</param>
/// <param name="Text">The text so far, with escapes decoded and control characters turned into spaces.</param>
/// <param name="IsComplete">Whether the string has closed, so <paramref name="Text"/> is final.</param>
internal sealed record StreamedLine(int Number, string Text, bool IsComplete);

/// <summary>
/// A pure state machine that reads an answer's JSON in chunks of any size and reports the partial value of the
/// watched string properties. It never builds the whole document and never throws: malformed JSON only means less
/// text. A chunk may end inside a property name, an escape or a <c>\uXXXX</c> sequence.
/// </summary>
/// <remarks>
/// A field is watched by its path: the property names from the root, array levels left out, joined with a dot
/// (<c>epics.stories.title</c>). A string inside an array of strings is never watched. The text is a draft for display
/// only, so this class does not validate anything; the answer is still read strictly into its record afterwards.
/// </remarks>
internal sealed class StreamedTextExtractor
{
    private readonly HashSet<string> _watchedPaths;
    private readonly List<Frame> _frames = [];
    private readonly StringBuilder _name = new();
    private readonly StringBuilder _value = new();
    private readonly StringBuilder _unicodeDigits = new();
    private readonly Dictionary<int, StreamedLine> _changes = [];

    private StringKind _string = StringKind.None;
    private bool _escaping;
    private bool _readingUnicode;
    private bool _nameTooLong;
    private bool _abandoned;
    private int _lines;
    private int _currentLine;
    private bool _openLineChanged;

    /// <summary>Creates an extractor that watches the given field paths.</summary>
    /// <param name="watchedPaths">The dotted paths of the string properties to report.</param>
    public StreamedTextExtractor(IEnumerable<string> watchedPaths)
    {
        ArgumentNullException.ThrowIfNull(watchedPaths);
        _watchedPaths = new HashSet<string>(watchedPaths, StringComparer.Ordinal);
    }

    private enum StringKind
    {
        None,
        Name,
        Ignored,
        Watched,
    }

    /// <summary>Reads the next chunk and returns the lines that changed in it, in line order. A line appears once per chunk.</summary>
    /// <param name="chunk">The next piece of the answer's JSON.</param>
    public IReadOnlyList<StreamedLine> Feed(string chunk)
    {
        ArgumentNullException.ThrowIfNull(chunk);

        _changes.Clear();
        foreach (char character in chunk)
        {
            if (_abandoned)
            {
                break;
            }

            if (_string == StringKind.None)
            {
                ReadStructure(character);
            }
            else
            {
                ReadStringCharacter(character);
            }
        }

        if (_string == StringKind.Watched && _openLineChanged)
        {
            Report(isComplete: false);
        }

        return [.. _changes.OrderBy(change => change.Key).Select(change => change.Value)];
    }

    private void ReadStructure(char character)
    {
        switch (character)
        {
            case '{':
                Open(isObject: true);
                break;
            case '[':
                Open(isObject: false);
                break;
            case '}' or ']':
                Close();
                break;
            case ',':
                NextMember();
                break;
            case ':':
                FinishName();
                break;
            case '"':
                StartString();
                break;
        }
    }

    private void Open(bool isObject)
    {
        if (_frames.Count >= AgentTextLimits.MaxNestingDepth)
        {
            _abandoned = true;
            return;
        }

        _frames.Add(new Frame(isObject, ExpectName: isObject, Name: null));
    }

    private void Close()
    {
        if (_frames.Count > 0)
        {
            _frames.RemoveAt(_frames.Count - 1);
        }
    }

    private void NextMember()
    {
        if (_frames.Count > 0 && _frames[^1].IsObject)
        {
            _frames[^1] = _frames[^1] with { ExpectName = true, Name = null };
        }
    }

    private void FinishName()
    {
        if (_frames.Count > 0 && _frames[^1].IsObject)
        {
            _frames[^1] = _frames[^1] with { ExpectName = false };
        }
    }

    private void StartString()
    {
        _escaping = false;
        _readingUnicode = false;
        Frame? top = _frames.Count > 0 ? _frames[^1] : null;

        if (top is { IsObject: true, ExpectName: true })
        {
            _string = StringKind.Name;
            _name.Clear();
            _nameTooLong = false;
        }
        else if (top is { IsObject: true } && IsWatched() && _lines < AgentTextLimits.MaxLinesPerAttempt)
        {
            _string = StringKind.Watched;
            _value.Clear();
            _openLineChanged = false;
            _currentLine = ++_lines;
        }
        else
        {
            _string = StringKind.Ignored;
        }
    }

    private bool IsWatched()
    {
        if (_frames.Any(frame => frame.IsObject && frame.Name is null))
        {
            return false;
        }

        return _watchedPaths.Contains(string.Join('.', _frames.Where(frame => frame.IsObject).Select(frame => frame.Name)));
    }

    private void ReadStringCharacter(char character)
    {
        if (_readingUnicode)
        {
            ReadUnicodeDigit(character);
        }
        else if (_escaping)
        {
            ReadEscape(character);
        }
        else if (character == '\\')
        {
            _escaping = true;
        }
        else if (character == '"')
        {
            EndString();
        }
        else
        {
            Append(character);
        }
    }

    private void ReadEscape(char character)
    {
        _escaping = false;
        switch (character)
        {
            case 'u':
                _readingUnicode = true;
                _unicodeDigits.Clear();
                break;
            case 'n' or 'r' or 't' or 'b' or 'f':
                Append(' ');
                break;
            default:
                Append(character);
                break;
        }
    }

    private void ReadUnicodeDigit(char character)
    {
        _unicodeDigits.Append(character);
        if (_unicodeDigits.Length < 4)
        {
            return;
        }

        _readingUnicode = false;
        if (int.TryParse(_unicodeDigits.ToString(), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int code))
        {
            Append((char)code);
        }
    }

    private void Append(char character)
    {
        char visible = char.IsControl(character) ? ' ' : character;

        switch (_string)
        {
            case StringKind.Name:
                AppendName(visible);
                break;
            case StringKind.Watched:
                AppendValue(visible);
                break;
        }
    }

    private void AppendName(char character)
    {
        if (_name.Length >= AgentTextLimits.MaxPropertyNameCharacters)
        {
            _nameTooLong = true;
            return;
        }

        _name.Append(character);
    }

    private void AppendValue(char character)
    {
        if (_value.Length >= AgentTextLimits.MaxCharactersPerLine)
        {
            return;
        }

        _value.Append(character);
        _openLineChanged = true;
    }

    private void EndString()
    {
        StringKind finished = _string;
        _string = StringKind.None;
        _escaping = false;
        _readingUnicode = false;

        if (finished == StringKind.Name && _frames.Count > 0)
        {
            _frames[^1] = _frames[^1] with { Name = _nameTooLong ? null : _name.ToString() };
        }
        else if (finished == StringKind.Watched)
        {
            Report(isComplete: true);
        }
    }

    private void Report(bool isComplete)
    {
        _openLineChanged = false;
        string text = VisibleText();
        if (text.Length == 0 && !isComplete)
        {
            return;
        }

        if (text.Length == 0)
        {
            _changes.Remove(_currentLine);
            return;
        }

        _changes[_currentLine] = new StreamedLine(_currentLine, text, isComplete);
    }

    /// <summary>The value so far, without a high surrogate that waits for its low half, and without edge spaces.</summary>
    private string VisibleText()
    {
        int length = _value.Length;
        if (length > 0 && char.IsHighSurrogate(_value[length - 1]))
        {
            length--;
        }

        return _value.ToString(0, length).Trim();
    }

    private readonly record struct Frame(bool IsObject, bool ExpectName, string? Name);
}
