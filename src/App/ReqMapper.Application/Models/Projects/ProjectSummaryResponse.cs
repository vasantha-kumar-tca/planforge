namespace ReqMapper.Application.Models.Projects;

/// <summary>One row of the project list.</summary>
public sealed record ProjectSummaryResponse(
    Guid Id,
    string Name,
    int DurationWeeks,
    int DocumentCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
