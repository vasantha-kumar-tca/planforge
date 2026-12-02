using Microsoft.EntityFrameworkCore;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Domain.Documents;
using ReqMapper.Infrastructure.Persistence;

namespace ReqMapper.Infrastructure.Documents;

/// <summary>
/// The one place outside the migrations that ignores the owner filter (ADR 0026, ADR 0012). Startup
/// recovery has no current user and must see every owner's unfinished documents. The queries read
/// IDs and owners only, never document content, and nothing in a request can reach this class.
/// An architecture test fails if any other file calls <c>IgnoreQueryFilters</c>.
/// </summary>
public sealed class IngestionRecoveryQueries(ReqMapperDbContext context)
{
    /// <summary>The documents of all owners that are not Ready or Failed, oldest first so they run in upload order.</summary>
    public async Task<IReadOnlyList<IngestionJob>> ListUnfinishedAsync(CancellationToken cancellationToken) =>
        await context.RequirementsDocuments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(document => document.Status != DocumentStatus.Ready && document.Status != DocumentStatus.Failed)
            .OrderBy(document => document.CreatedAt)
            .ThenBy(document => document.Id)
            .Select(document => new IngestionJob(document.Id, document.OwnerId))
            .ToListAsync(cancellationToken);

    /// <summary>The IDs of every document of every owner, to tell which stored files belong to nobody.</summary>
    public async Task<IReadOnlySet<DocumentId>> ListAllDocumentIdsAsync(CancellationToken cancellationToken) =>
        (await context.RequirementsDocuments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Select(document => document.Id)
            .ToListAsync(cancellationToken))
        .ToHashSet();
}
