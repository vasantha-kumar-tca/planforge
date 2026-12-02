using ReqMapper.Application.Contracts.Models.Projects;
using ReqMapper.Application.Models.Documents;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Projects;

namespace ReqMapper.Application.Models.Projects;

/// <summary>Maps projects to their response DTOs.</summary>
internal static class ProjectMappings
{
    public static ProjectSummaryResponse ToSummary(this ProjectListing listing) => new(
        listing.Project.Id.Value,
        listing.Project.Name,
        listing.Project.DurationWeeks,
        listing.DocumentCount,
        listing.Project.CreatedAt,
        listing.Project.UpdatedAt);

    /// <summary>The documents are shown oldest first; the ID breaks ties so the order is stable.</summary>
    public static ProjectDetailResponse ToDetail(this Project project, IReadOnlyList<RequirementsDocument> documents) => new(
        project.Id.Value,
        project.Name,
        project.DurationWeeks,
        project.CreatedAt,
        project.UpdatedAt,
        [
            .. documents
                .OrderBy(document => document.CreatedAt)
                .ThenBy(document => document.Id.Value)
                .Select(document => document.ToResponse()),
        ]);
}
