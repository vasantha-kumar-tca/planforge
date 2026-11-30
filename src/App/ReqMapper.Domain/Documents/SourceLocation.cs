namespace ReqMapper.Domain.Documents;

/// <summary>
/// Where a chunk came from in the original document, so a later answer can point back at it.
/// Page and slide are empty for text formats.
/// </summary>
public sealed record SourceLocation
{
    /// <summary>The longest accepted <see cref="HeadingPath"/>, in characters.</summary>
    public const int MaxHeadingPathLength = 1000;

    /// <exception cref="ArgumentOutOfRangeException">
    /// A line, page or slide number below 1, an end line before the start line, or a heading path
    /// longer than <see cref="MaxHeadingPathLength"/>.
    /// </exception>
    public SourceLocation(
        string? headingPath, int startLine, int endLine, int? pageNumber = null, int? slideNumber = null)
    {
        if (headingPath is not null)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(headingPath.Length, MaxHeadingPathLength);
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(startLine, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(endLine, startLine);
        if (pageNumber is not null)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber.Value, 1);
        }

        if (slideNumber is not null)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(slideNumber.Value, 1);
        }

        HeadingPath = headingPath;
        StartLine = startLine;
        EndLine = endLine;
        PageNumber = pageNumber;
        SlideNumber = slideNumber;
    }

    /// <summary>The headings above the chunk, such as <c>Billing &gt; Invoices</c>; empty before the first heading.</summary>
    public string? HeadingPath { get; }

    /// <summary>The first line of the chunk, counted from 1.</summary>
    public int StartLine { get; }

    /// <summary>The last line of the chunk.</summary>
    public int EndLine { get; }

    public int? PageNumber { get; }

    public int? SlideNumber { get; }
}
