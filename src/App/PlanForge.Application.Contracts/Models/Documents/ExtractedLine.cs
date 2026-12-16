namespace PlanForge.Application.Contracts.Models.Documents;

/// <summary>One line of extracted text.</summary>
/// <param name="Number">The line number in the document, counted from 1.</param>
/// <param name="Text">
/// The line without its line ending. For a heading line this is the heading's title only (no
/// <c>#</c> marks), because the chunker uses it as the heading's name.
/// </param>
/// <param name="HeadingLevel">1 for a top-level heading, 2 for the next level, and so on; <see langword="null"/> for body text.</param>
public sealed record ExtractedLine(int Number, string Text, int? HeadingLevel);
