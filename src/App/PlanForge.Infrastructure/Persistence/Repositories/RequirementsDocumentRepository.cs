using Microsoft.EntityFrameworkCore;
using PlanForge.Application.Contracts.Repositories.Documents;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Projects;

namespace PlanForge.Infrastructure.Persistence.Repositories;

/// <summary>
/// Stores requirements documents in PostgreSQL. It never filters by owner: the context's owner
/// filter does, so another owner's documents are simply not there (ADR 0012).
/// </summary>
public sealed class RequirementsDocumentRepository(PlanForgeDbContext context) : IRequirementsDocumentRepository
{
    public async Task<IReadOnlyList<RequirementsDocument>> ListForProjectAsync(
        ProjectId projectId, CancellationToken cancellationToken) =>
        await context.RequirementsDocuments
            .AsNoTracking()
            .Where(document => document.ProjectId == projectId)
            .OrderBy(document => document.CreatedAt)
            .ThenBy(document => document.Id)
            .ToListAsync(cancellationToken);

    public Task<RequirementsDocument?> FindAsync(DocumentId id, CancellationToken cancellationToken) =>
        context.RequirementsDocuments.FirstOrDefaultAsync(document => document.Id == id, cancellationToken);

    public void Add(RequirementsDocument document) => context.RequirementsDocuments.Add(document);

    public void Remove(RequirementsDocument document) => context.RequirementsDocuments.Remove(document);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
