using Microsoft.EntityFrameworkCore;
using PlanForge.Application.Contracts.Repositories.Documents;
using PlanForge.Domain.Documents;

namespace PlanForge.Infrastructure.Persistence.Repositories;

/// <summary>Stores document chunks in PostgreSQL. Only the current owner's chunks are visible (ADR 0012).</summary>
public sealed class DocumentChunkStore(PlanForgeDbContext context) : IDocumentChunkStore
{
    public async Task AddRangeAsync(IReadOnlyList<DocumentChunk> chunks, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chunks);

        context.DocumentChunks.AddRange(chunks);
        await context.SaveChangesAsync(cancellationToken);

        // Saved chunks can be large and are never read again here, so the context lets them go.
        foreach (DocumentChunk chunk in chunks)
        {
            context.Entry(chunk).State = EntityState.Detached;
        }
    }

    public Task DeleteForDocumentAsync(DocumentId documentId, CancellationToken cancellationToken) =>
        context.DocumentChunks
            .Where(chunk => chunk.DocumentId == documentId)
            .ExecuteDeleteAsync(cancellationToken);
}
