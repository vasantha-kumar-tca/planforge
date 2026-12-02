using ReqMapper.Application.Models.Documents;

namespace ReqMapper.Application.Models.Projects;

/// <summary>A project with its documents, oldest first.</summary>
public sealed record ProjectDetailResponse(
    Guid Id,
    string Name,
    int DurationWeeks,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<DocumentResponse> Documents);
