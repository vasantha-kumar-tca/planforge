using PlanForge.Application.Contracts.Models.Projects;
using PlanForge.Domain.Projects;

namespace PlanForge.Application.Contracts.Repositories.Projects;

/// <summary>
/// Port: where projects are stored. Only the current owner's projects are visible, so a project of
/// another owner is simply not found. Removing a project also removes its documents and their chunks.
/// </summary>
public interface IProjectRepository
{
    /// <summary>All projects of the current owner with their document counts, in no particular order. Not tracked.</summary>
    Task<IReadOnlyList<ProjectListing>> ListAsync(CancellationToken cancellationToken);

    /// <summary>The tracked project, or <see langword="null"/> when there is none with this ID (or it is another owner's).</summary>
    Task<Project?> FindAsync(ProjectId id, CancellationToken cancellationToken);

    void Add(Project project);

    void Remove(Project project);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
