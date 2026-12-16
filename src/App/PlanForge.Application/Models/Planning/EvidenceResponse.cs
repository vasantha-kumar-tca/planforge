namespace PlanForge.Application.Models.Planning;

/// <summary>A verified quote and where it is: the page or slide, and the headings above it.</summary>
public sealed record EvidenceResponse(
    int Id,
    string Quote,
    Guid DocumentId,
    string DocumentName,
    string? HeadingPath,
    int StartLine,
    int EndLine,
    int? PageNumber,
    int? SlideNumber);
