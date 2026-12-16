namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>Where a passage is in a document, in terms a person can look up.</summary>
/// <param name="DocumentId">The document's identifier.</param>
/// <param name="DocumentName">The document's file name, for display.</param>
/// <param name="HeadingPath">The headings above the passage, or <see langword="null"/> when there are none.</param>
/// <param name="StartLine">The first line of the passage.</param>
/// <param name="EndLine">The last line of the passage.</param>
/// <param name="PageNumber">The page, or <see langword="null"/> when the document has no pages.</param>
/// <param name="SlideNumber">The slide, or <see langword="null"/> when the document has no slides.</param>
public sealed record SourceLocation(
    Guid DocumentId,
    string DocumentName,
    string? HeadingPath,
    int StartLine,
    int EndLine,
    int? PageNumber,
    int? SlideNumber);
