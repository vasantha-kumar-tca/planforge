using ReqMapper.Application.Contracts.Models.Projects;
using ReqMapper.Application.Contracts.Repositories.Projects;
using ReqMapper.Application.Models.Projects;

namespace ReqMapper.Application.Services.Projects;

/// <summary>Lists the current owner's projects, ordered by name (ignoring case), then ID.</summary>
public sealed class ListProjectsHandler(IProjectRepository repository)
{
    public async Task<IReadOnlyList<ProjectSummaryResponse>> HandleAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<ProjectListing> listings = await repository.ListAsync(cancellationToken);

        return
        [
            .. listings
                .OrderBy(listing => listing.Project.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(listing => listing.Project.Id.Value)
                .Select(listing => listing.ToSummary()),
        ];
    }
}
