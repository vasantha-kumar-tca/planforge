using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Domain.Documents;
using PlanForge.Infrastructure.Persistence;

namespace PlanForge.Infrastructure.Agents;

/// <summary>
/// Adapter: gives the planning workflow the text chunks of a run's documents. Only the documents the
/// run snapshotted are read, in the snapshot's order, and only the current owner's data is visible
/// (ADR 0012). It reads through its own short-lived context per call so it never shares a context
/// with the run's consumer, which writes at the same time.
/// </summary>
public sealed class EfRequirementsDocumentSource(IDbContextFactory<PlanForgeDbContext> contextFactory) : IRequirementsDocumentSource
{
    public async ValueTask<int> CountChunksAsync(ProjectRef project, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(project);

        await using PlanForgeDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken);
        DocumentId[] documentIds = ToDocumentIds(project);
        return await context.DocumentChunks.CountAsync(chunk => documentIds.Contains(chunk.DocumentId), cancellationToken);
    }

    public async IAsyncEnumerable<RequirementsChunk> ReadChunksAsync(
        ProjectRef project,
        ChunkPosition after,
        int maxCount,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCount, 1);

        await using PlanForgeDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken);
        DocumentId[] documentIds = ToDocumentIds(project);
        Dictionary<DocumentId, string> names = await context.RequirementsDocuments
            .AsNoTracking()
            .Where(document => documentIds.Contains(document.Id))
            .ToDictionaryAsync(document => document.Id, document => document.DisplayFileName.Value, cancellationToken);

        int returned = 0;
        for (int ordinal = Math.Max(after.DocumentOrdinal, 0); ordinal < documentIds.Length && returned < maxCount; ordinal++)
        {
            DocumentId documentId = documentIds[ordinal];
            int afterIndex = ordinal == after.DocumentOrdinal ? after.ChunkIndex : -1;

            List<DocumentChunk> page = await context.DocumentChunks
                .AsNoTracking()
                .Where(chunk => chunk.DocumentId == documentId && chunk.Index > afterIndex)
                .OrderBy(chunk => chunk.Index)
                .Take(maxCount - returned)
                .ToListAsync(cancellationToken);

            foreach (DocumentChunk chunk in page)
            {
                yield return ToRequirementsChunk(ordinal, chunk, names.GetValueOrDefault(documentId, DisplayFileName.UntitledValue));
                returned++;
            }
        }
    }

    private static DocumentId[] ToDocumentIds(ProjectRef project) =>
        [.. project.DocumentIds.Select(id => new DocumentId(id))];

    private static RequirementsChunk ToRequirementsChunk(int ordinal, DocumentChunk chunk, string documentName) =>
        new(new ChunkPosition(ordinal, chunk.Index), chunk.Text, ToSourceLocation(chunk.DocumentId, documentName, chunk.Location))
        {
            Sections =
            [
                .. chunk.Sections.Select(section => new SectionStart(
                    section.CharacterOffset,
                    ToSourceLocation(chunk.DocumentId, documentName, section.Location))),
            ],
        };

    private static PlanForge.Agents.Abstractions.Planning.SourceLocation ToSourceLocation(
        DocumentId documentId, string documentName, PlanForge.Domain.Documents.SourceLocation location) =>
        new(
            documentId.Value,
            documentName,
            location.HeadingPath,
            location.StartLine,
            location.EndLine,
            location.PageNumber,
            location.SlideNumber);
}
