namespace PlanForge.Agents.Presentation.Fitting;

/// <summary>One font size to try, and how many lines of it the box holds.</summary>
/// <param name="Points">The font size in points.</param>
/// <param name="MaxLines">The most lines the text may take at this size.</param>
internal readonly record struct FitStep(double Points, int MaxLines);

/// <summary>The outcome of fitting a text into a box.</summary>
/// <param name="Text">The text to write: the original, or a shortened copy that ends in an ellipsis.</param>
/// <param name="Points">The font size that fits.</param>
/// <param name="Lines">The lines the text wraps to at that size.</param>
/// <param name="Shortened">Whether the text had to be shortened.</param>
internal sealed record TextFitResult(string Text, double Points, IReadOnlyList<string> Lines, bool Shortened);

/// <summary>
/// Finds the first font step at which a text fits a box (ADR 0056). When no step fits, the text is shortened at the last word that
/// fits, with an ellipsis: the last resort, only past a line cap.
/// </summary>
internal static class TextFit
{
    private const string Ellipsis = "…";

    /// <summary>How many lines of <paramref name="points"/> fit in <paramref name="heightInches"/> (at least one).</summary>
    public static int LinesThatFit(double heightInches, double points) =>
        Math.Max(1, (int)Math.Floor((heightInches / TextMeasure.LineHeight(points)) + 1e-9));

    /// <summary>One step per font size, each holding as many lines as fit in <paramref name="heightInches"/>.</summary>
    public static FitStep[] StepsForHeight(double heightInches, params double[] points) =>
        [.. points.Select(size => new FitStep(size, LinesThatFit(heightInches, size)))];

    /// <summary>Fits <paramref name="text"/> into a box <paramref name="widthInches"/> wide, trying the steps in order.</summary>
    public static TextFitResult Fit(string text, IReadOnlyList<FitStep> steps, bool bold, double widthInches)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfZero(steps.Count);

        foreach (FitStep step in steps)
        {
            IReadOnlyList<string> lines = TextMeasure.Wrap(text, step.Points, bold, widthInches);
            if (lines.Count <= step.MaxLines)
            {
                return new TextFitResult(text, step.Points, lines, false);
            }
        }

        FitStep last = steps[^1];
        string shortened = Shorten(text, last.Points, bold, widthInches, last.MaxLines);

        return new TextFitResult(shortened, last.Points, TextMeasure.Wrap(shortened, last.Points, bold, widthInches), true);
    }

    /// <summary>
    /// Returns <paramref name="text"/> when it fits <paramref name="maxLines"/> lines; otherwise the longest start of it, cut at a
    /// word, that fits with an ellipsis.
    /// </summary>
    public static string Shorten(string text, double points, bool bold, double widthInches, int maxLines)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (TextMeasure.LineCount(text, points, bold, widthInches) <= maxLines)
        {
            return text;
        }

        string[] words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        int wordCount = LargestFitting(words.Length, count => Fits(string.Join(' ', words.Take(count)), points, bold, widthInches, maxLines));
        if (wordCount > 0)
        {
            return string.Join(' ', words.Take(wordCount)).TrimEnd(',', ';', ':') + Ellipsis;
        }

        string first = words.Length == 0 ? string.Empty : words[0];
        int characterCount = LargestFitting(first.Length, count => Fits(first[..count], points, bold, widthInches, maxLines));

        return first[..characterCount] + Ellipsis;
    }

    /// <summary>
    /// Like <see cref="Shorten"/>, but the result always ends in <paramref name="suffix"/>: only <paramref name="text"/> is cut, so a marker
    /// such as "(Potential gap)" is never lost. A text that fits whole is returned with the suffix.
    /// </summary>
    public static string ShortenBefore(string text, string suffix, double points, bool bold, double widthInches, int maxLines)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(suffix);

        if (TextMeasure.LineCount(text + suffix, points, bold, widthInches) <= maxLines)
        {
            return text + suffix;
        }

        string[] words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        bool FitsWords(int count) => TextMeasure.LineCount(string.Join(' ', words.Take(count)) + Ellipsis + suffix, points, bold, widthInches) <= maxLines;
        int wordCount = LargestFitting(words.Length, FitsWords);
        if (wordCount > 0)
        {
            return string.Join(' ', words.Take(wordCount)).TrimEnd(',', ';', ':') + Ellipsis + suffix;
        }

        string first = words.Length == 0 ? string.Empty : words[0];
        int characterCount = LargestFitting(first.Length, count => TextMeasure.LineCount(first[..count] + Ellipsis + suffix, points, bold, widthInches) <= maxLines);

        return first[..characterCount] + Ellipsis + suffix;
    }

    private static bool Fits(string candidate, double points, bool bold, double widthInches, int maxLines) =>
        TextMeasure.LineCount(candidate + Ellipsis, points, bold, widthInches) <= maxLines;

    // The largest count in 0..max for which fits(count) holds, assuming it holds up to some count and fails after (binary search).
    private static int LargestFitting(int max, Func<int, bool> fits)
    {
        int low = 0;
        int high = max;
        while (low < high)
        {
            int middle = (low + high + 1) / 2;
            if (fits(middle))
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return low;
    }
}
