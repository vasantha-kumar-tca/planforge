using ReqMapper.Application.Documents;

namespace ReqMapper.Application.Projects;

/// <summary>A project with its documents, oldest first.</summary>
public sealed record ProjectDetailResponse(
    Guid Id,
    string Name,
    int DurationWeeks,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<DocumentResponse> Documents);
