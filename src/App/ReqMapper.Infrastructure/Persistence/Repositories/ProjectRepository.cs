using Microsoft.EntityFrameworkCore;
using ReqMapper.Application.Contracts.Models.Projects;
using ReqMapper.Application.Contracts.Repositories.Projects;
using ReqMapper.Domain.Projects;

namespace ReqMapper.Infrastructure.Persistence.Repositories;

/// <summary>
/// Stores projects in PostgreSQL. It never filters by owner: the context's owner filter does,
/// so another owner's projects are simply not there (ADR 0012). Removing a project removes its
/// documents and their chunks through the cascading foreign keys.
/// </summary>
public sealed class ProjectRepository(ReqMapperDbContext context) : IProjectRepository
{
    public async Task<IReadOnlyList<ProjectListing>> ListAsync(CancellationToken cancellationToken)
    {
        var rows = await context.Projects
            .AsNoTracking()
            .Select(project => new
            {
                Project = project,
                DocumentCount = context.RequirementsDocuments.Count(document => document.ProjectId == project.Id),
            })
            .ToListAsync(cancellationToken);

        return [.. rows.Select(row => new ProjectListing(row.Project, row.DocumentCount))];
    }

    public Task<Project?> FindAsync(ProjectId id, CancellationToken cancellationToken) =>
        context.Projects.FirstOrDefaultAsync(project => project.Id == id, cancellationToken);

    public void Add(Project project) => context.Projects.Add(project);

    public void Remove(Project project) => context.Projects.Remove(project);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
