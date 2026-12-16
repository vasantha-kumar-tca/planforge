using PlanForge.Domain.Documents;
using PlanForge.Domain.Projects;

namespace PlanForge.Application.Contracts.Repositories.Documents;

/// <summary>
/// Port: where requirements documents are stored. Only the current owner's documents are visible,
/// so a document of another owner is simply not found.
/// </summary>
public interface IRequirementsDocumentRepository
{
    /// <summary>The documents of one project, oldest first. Not tracked.</summary>
    Task<IReadOnlyList<RequirementsDocument>> ListForProjectAsync(ProjectId projectId, CancellationToken cancellationToken);

    /// <summary>The tracked document, or <see langword="null"/> when there is none with this ID (or it is another owner's).</summary>
    Task<RequirementsDocument?> FindAsync(DocumentId id, CancellationToken cancellationToken);

    void Add(RequirementsDocument document);

    /// <summary>Removes the document. The database removes its chunks with it.</summary>
    void Remove(RequirementsDocument document);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
