using ReqMapper.Domain.Documents;

namespace ReqMapper.Application.Helpers.Documents.Chunking;

/// <summary>
/// The headings above the current line, as the path <c>A &gt; B &gt; C</c>. A path longer than
/// <see cref="SourceLocation.MaxHeadingPathLength"/> keeps its deepest headings and starts with
/// <c>… &gt; </c> in place of the outer ones; a single heading that is still too long is cut and
/// ends with <c>…</c>. The result is always within the limit and depends only on the headings.
/// </summary>
internal sealed class HeadingTrail
{
    private const string Separator = " > ";
    private const string OuterHeadingsElided = "… > ";
    private const string Ellipsis = "…";

    private readonly List<Heading> _headings = [];

    /// <summary>The current path, or <see langword="null"/> before the first heading.</summary>
    public string? Path => _headings.Count == 0 ? null : Shorten([.. _headings.Select(heading => heading.Title)]);

    /// <summary>A heading of this level starts: it closes every open heading of the same or a deeper level.</summary>
    public void Enter(int level, string title)
    {
        _headings.RemoveAll(heading => heading.Level >= level);
        _headings.Add(new Heading(level, title));
    }

    private static string Shorten(IReadOnlyList<string> titles)
    {
        string full = Join(titles, 0);
        if (full.Length <= SourceLocation.MaxHeadingPathLength)
        {
            return full;
        }

        for (int first = 1; first < titles.Count; first++)
        {
            string deepest = Join(titles, first);
            if (OuterHeadingsElided.Length + deepest.Length <= SourceLocation.MaxHeadingPathLength)
            {
                return OuterHeadingsElided + deepest;
            }
        }

        return CutLastHeading(titles);
    }

    private static string CutLastHeading(IReadOnlyList<string> titles)
    {
        string prefix = titles.Count > 1 ? OuterHeadingsElided : string.Empty;
        int room = SourceLocation.MaxHeadingPathLength - prefix.Length - Ellipsis.Length;
        string last = titles[^1];

        // Never leave half of a surrogate pair, which is not valid text.
        string cut = last[..room];
        if (char.IsHighSurrogate(cut[^1]))
        {
            cut = cut[..^1];
        }

        return prefix + cut + Ellipsis;
    }

    private static string Join(IReadOnlyList<string> titles, int first) =>
        string.Join(Separator, titles.Skip(first));

    private readonly record struct Heading(int Level, string Title);
}
