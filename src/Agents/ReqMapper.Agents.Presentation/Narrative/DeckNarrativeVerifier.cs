using System.Globalization;
using System.Text.RegularExpressions;
using ReqMapper.Agents.Abstractions.Presentation;
using ReqMapper.Agents.Presentation.Planning;

namespace ReqMapper.Agents.Presentation.Narrative;

/// <summary>
/// Checks the agent's prose against the request (ADR 0014, ADR 0051). A narrative is accepted only if it has every part, no
/// number is spelled out in words, every digit figure is one the text's own slides show, no text is over its length and every
/// section is one the outline lists. A section text may use only the figures of that section's slides; the summary only the four
/// figures of the summary. A rejected narrative is replaced as a whole by <see cref="FallbackNarrative"/>: half-trusted prose is
/// worse than fixed wording. It cannot tell that a valid figure was given the wrong wording.
/// </summary>
internal static partial class DeckNarrativeVerifier
{
    private const decimal PercentPerFraction = 100m;

    /// <summary>Number words that would let a figure pass unchecked. "one" is left out: it is mostly a pronoun in plain prose.</summary>
    private static readonly string[] _numberWords =
    [
        "zero", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve", "thirteen", "fourteen",
        "fifteen", "sixteen", "seventeen", "eighteen", "nineteen", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty",
        "ninety", "hundred", "hundreds", "thousand", "thousands", "million", "millions", "dozen", "dozens", "half", "quarter",
        "double", "triple", "twice", "thrice",
    ];

    private static readonly Regex _numberWordPattern = new(
        $@"\b(?:{string.Join('|', _numberWords)})\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    /// <summary>Why a narrative was rejected, or <see langword="null"/> when it is acceptable. The reason names no number or text.</summary>
    public static string? FindProblem(DeckNarrative narrative, DeckRequest request, DeckOutline outline)
    {
        ArgumentNullException.ThrowIfNull(narrative);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(outline);

        if (IsIncomplete(narrative))
        {
            return "The narrative is missing a part.";
        }

        return TextProblem("The summary", narrative.Summary, DeckLimits.SummaryMaxLength, SummaryNumbers(request))
            ?? SectionsProblem(narrative.Sections, request, outline);
    }

    // The deserialiser refuses a missing or null member but not a null inside the list; the agent and the verifier both ask this.
    public static bool IsIncomplete(DeckNarrative narrative) =>
        narrative.Summary is null
        || narrative.Sections is null
        || narrative.Sections.Any(text => text is null || text.Section is null || text.Text is null);

    private static string? SectionsProblem(IReadOnlyList<DeckSectionText> texts, DeckRequest request, DeckOutline outline)
    {
        IReadOnlyList<string> sections = outline.Sections;
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (DeckSectionText text in texts)
        {
            if (!sections.Contains(text.Section, StringComparer.Ordinal))
            {
                return "A section text names a section that is not in the deck.";
            }

            if (!seen.Add(text.Section))
            {
                return "A section has more than one text.";
            }

            string? problem = TextProblem("A section text", text.Text, DeckLimits.SectionTextMaxLength, SectionNumbers(text.Section, request, outline));
            if (problem is not null)
            {
                return problem;
            }
        }

        return null;
    }

    private static string? TextProblem(string subject, string text, int maxLength, HashSet<decimal> allowed)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return $"{subject} is empty.";
        }

        if (text.Length > maxLength)
        {
            return $"{subject} is longer than {maxLength.ToString(CultureInfo.InvariantCulture)} characters.";
        }

        if (_numberWordPattern.IsMatch(text))
        {
            return $"{subject} spells out a number.";
        }

        return NumbersIn(text).All(allowed.Contains) ? null : $"{subject} contains a number that is not on its slides.";
    }

    /// <summary>The summary's own figures: tasks, estimated, assigned and skill gap hours, and the version it is about.</summary>
    private static HashSet<decimal> SummaryNumbers(DeckRequest request)
    {
        HashSet<decimal> numbers =
        [
            request.VersionNumber,
            request.Totals.TaskCount,
            request.Totals.EstimatedHours,
            request.Totals.AssignedHours,
            request.Totals.SkillGapHours,
        ];
        numbers.UnionWith(NumbersIn(request.ProjectName));

        return numbers;
    }

    /// <summary>The numbers on the slides of the section, and the number of rows the section lists.</summary>
    private static HashSet<decimal> SectionNumbers(string section, DeckRequest request, DeckOutline outline)
    {
        HashSet<decimal> numbers = [.. outline.SlidesOf(section).SelectMany(SlideStrings).SelectMany(NumbersIn)];
        numbers.UnionWith(RowCounts(section, request).Select(count => (decimal)count));

        return numbers;
    }

    private static IEnumerable<int> RowCounts(string section, DeckRequest request) =>
        section switch
        {
            DeckSections.Stack => [request.Stack.Count, request.Stack.Count(StackOrigin.IsMandated), request.Stack.Count(choice => !StackOrigin.IsMandated(choice))],
            DeckSections.Blueprint => [request.Stack.Count],
            DeckSections.Utilisation => [request.Members.Count],
            DeckSections.RisksAndGaps => [request.SkillGaps.Count, request.Risks.Count],
            DeckSections.SkillGaps => [request.SkillGaps.Count],
            DeckSections.Risks => [request.Risks.Count],
            DeckSections.Breakdown => [request.Totals.EpicCount, request.Totals.StoryCount, request.Totals.TaskCount],
            _ => [],
        };

    // Every string a slide shows, so a narrative may quote any figure the audience can read on its slides.
    private static IEnumerable<string> SlideStrings(DeckSlide slide)
    {
        IEnumerable<string?> own = [slide.Title, slide.Subtitle, slide.Teaser, slide.Number, slide.NoneFoundHeading, slide.NoneFoundText, slide.MoreLine];
        IEnumerable<string> figures = slide.Figures.SelectMany(figure => new[] { figure.Label, figure.Value });
        IEnumerable<string> table = slide.Table is null ? [] : [.. slide.Table.Columns.Select(column => column.Header), .. slide.Table.Rows.SelectMany(row => row.Select(cell => cell.Text))];

        return [.. own.OfType<string>(), .. figures, .. slide.Lines, .. table, .. ChartStrings(slide.Chart)];
    }

    private static IEnumerable<string> ChartStrings(DeckChart? chart)
    {
        if (chart is null)
        {
            return [];
        }

        IEnumerable<string> bars = chart.Bars.SelectMany(bar => new[] { bar.Category, ChartValue(chart.Kind, bar.Value) });
        IEnumerable<string> ceiling = chart.Ceiling is { } value ? [DeckFormat.Number(value * PercentPerFraction)] : [];
        IEnumerable<string> side = chart.Side.SelectMany(figure => new[] { figure.Label, figure.Value });

        return [.. bars, .. ceiling, .. side, .. chart.SideHeading is null ? [] : new[] { chart.SideHeading }, .. chart.SideLines];
    }

    private static string ChartValue(ChartKind kind, decimal value) =>
        kind == ChartKind.Utilisation ? DeckFormat.Percent(value * PercentPerFraction) : DeckFormat.Hours(value);

    /// <summary>The numbers written in a text, normalised: "1,200", "1 200" and "1200" are one number; "12.5%" is 12.5.</summary>
    private static IEnumerable<decimal> NumbersIn(string text) =>
        NumberPattern().Matches(text).Select(match => decimal.TryParse(
            SeparatorPattern().Replace(match.Value, string.Empty), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value) ? value : decimal.MinValue);

    [GeneratedRegex(@"\d{1,3}(?:[,\s  ]\d{3})+(?:\.\d+)?|\d+(?:\.\d+)?")]
    private static partial Regex NumberPattern();

    [GeneratedRegex(@"[,\s  ]")]
    private static partial Regex SeparatorPattern();
}
