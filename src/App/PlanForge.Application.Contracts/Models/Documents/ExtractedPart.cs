namespace PlanForge.Application.Contracts.Models.Documents;

/// <summary>A run of extracted lines: a whole text file, or one page or slide of a richer format.</summary>
/// <param name="Lines">The lines, in document order.</param>
/// <param name="PageNumber">The page the lines are on, or <see langword="null"/> for formats without pages.</param>
/// <param name="SlideNumber">The slide the lines are on, or <see langword="null"/> for formats without slides.</param>
/// <param name="PercentComplete">How much of the file has been read, 0 to 100, or <see langword="null"/> when unknown.</param>
public sealed record ExtractedPart(
    IReadOnlyList<ExtractedLine> Lines, int? PageNumber, int? SlideNumber, int? PercentComplete);
