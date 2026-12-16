namespace PlanForge.Application.Models.Documents;

/// <summary>A requirements document as the client sees it. Status, source and format are the enum names.</summary>
public sealed record DocumentResponse(
    Guid Id,
    Guid ProjectId,
    string FileName,
    string Source,
    string? Format,
    long SizeBytes,
    string Status,
    int ProcessingAttempts,
    int? ChunkCount,
    DocumentFailureResponse? Failure,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
