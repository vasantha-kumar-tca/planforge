using System.Text;

namespace PlanForge.Agents.Presentation.Fitting;

/// <summary>
/// Measures text without a font: the width of a string, and where a greedy word wrap breaks it. Pure functions, in inches and points.
/// A word wider than the line breaks after <c>/ . - _</c>, else by character, as PowerPoint breaks it.
/// </summary>
internal static class TextMeasure
{
    /// <summary>The height of a line is this many times the font size.</summary>
    public const double LineHeightFactor = 1.2;

    private const double PointsPerInch = 72;
    private const string BreakAfter = "/.-_";
    private const double Tolerance = 1e-9;

    /// <summary>The width in inches of <paramref name="text"/> on one line.</summary>
    public static double Width(string text, double points, bool bold)
    {
        ArgumentNullException.ThrowIfNull(text);

        double em = text.Sum(CharacterWidths.Em);

        return em * points / PointsPerInch * (bold ? CharacterWidths.BoldFactor : 1.0) * CharacterWidths.SafetyMargin;
    }

    /// <summary>The height in inches of one line.</summary>
    public static double LineHeight(double points) => points * LineHeightFactor / PointsPerInch;

    /// <summary>The height in inches of <paramref name="lines"/> lines.</summary>
    public static double LinesHeight(int lines, double points) => lines * LineHeight(points);

    /// <summary>The lines of <paramref name="text"/> wrapped to <paramref name="widthInches"/>. Empty text has no lines.</summary>
    public static IReadOnlyList<string> Wrap(string text, double points, bool bold, double widthInches)
    {
        ArgumentNullException.ThrowIfNull(text);

        List<string> lines = [];
        string current = string.Empty;
        double spaceWidth = Width(" ", points, bold);

        foreach (string word in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (Width(word, points, bold) > widthInches + Tolerance)
            {
                AddNonEmpty(lines, current);
                List<string> pieces = Break(word, points, bold, widthInches);
                lines.AddRange(pieces.Take(pieces.Count - 1));
                current = pieces[^1];
            }
            else if (current.Length == 0)
            {
                current = word;
            }
            else if (Width(current, points, bold) + spaceWidth + Width(word, points, bold) <= widthInches + Tolerance)
            {
                current = current + " " + word;
            }
            else
            {
                lines.Add(current);
                current = word;
            }
        }

        AddNonEmpty(lines, current);

        return lines;
    }

    /// <summary>The number of lines of <paramref name="text"/> wrapped to <paramref name="widthInches"/>.</summary>
    public static int LineCount(string text, double points, bool bold, double widthInches) => Wrap(text, points, bold, widthInches).Count;

    private static void AddNonEmpty(List<string> lines, string line)
    {
        if (line.Length > 0)
        {
            lines.Add(line);
        }
    }

    // Splits a word that is wider than the line into pieces that fit: after / . - _ where possible, else by character.
    private static List<string> Break(string word, double points, bool bold, double widthInches)
    {
        List<string> pieces = [];
        StringBuilder piece = new();
        foreach (string segment in Segments(word))
        {
            if (piece.Length > 0 && Width(piece.ToString() + segment, points, bold) > widthInches + Tolerance)
            {
                pieces.Add(piece.ToString());
                piece.Clear();
            }

            foreach (char character in segment)
            {
                if (piece.Length > 0 && Width(piece.ToString() + character, points, bold) > widthInches + Tolerance)
                {
                    pieces.Add(piece.ToString());
                    piece.Clear();
                }

                piece.Append(character);
            }
        }

        pieces.Add(piece.ToString());

        return pieces;
    }

    private static IEnumerable<string> Segments(string word)
    {
        int start = 0;
        for (int index = 0; index < word.Length; index++)
        {
            if (BreakAfter.Contains(word[index], StringComparison.Ordinal))
            {
                yield return word[start..(index + 1)];
                start = index + 1;
            }
        }

        if (start < word.Length)
        {
            yield return word[start..];
        }
    }
}
