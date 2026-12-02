using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ReqMapper.Application.Contracts.Handlers.Documents;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Results;
using ReqMapper.Infrastructure.Ownership;

namespace ReqMapper.Infrastructure.Documents;

/// <summary>
/// When the app starts, picks up the documents that were unfinished when it last stopped (ADR 0026).
/// Each one is recovered in a scope of its owner: back in the queue, or Failed after too many
/// attempts. Files that belong to no document (a crashed upload or a failed delete) are deleted.
/// It runs in <see cref="StartAsync"/> after the database is migrated and before the worker starts,
/// so no request is served half-recovered.
/// </summary>
public sealed partial class IngestionRecoveryService(
    IServiceScopeFactory scopeFactory,
    LocalDocumentFileStore fileStore,
    ILogger<IngestionRecoveryService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        IReadOnlySet<DocumentId> knownDocuments = await RecoverUnfinishedAsync(cancellationToken);
        await DeleteOrphanFilesAsync(knownDocuments, cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <returns>The IDs of all documents, as they were before the recovery changed anything.</returns>
    private async Task<IReadOnlySet<DocumentId>> RecoverUnfinishedAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<IngestionJob> unfinished;
        IReadOnlySet<DocumentId> knownDocuments;
        await using (AsyncServiceScope queryScope = scopeFactory.CreateAsyncScope())
        {
            var queries = queryScope.ServiceProvider.GetRequiredService<IngestionRecoveryQueries>();
            unfinished = await queries.ListUnfinishedAsync(cancellationToken);
            knownDocuments = await queries.ListAllDocumentIdsAsync(cancellationToken);
        }

        foreach (IngestionJob job in unfinished)
        {
            await RecoverAsync(job, cancellationToken);
        }

        return knownDocuments;
    }

    private async Task RecoverAsync(IngestionJob job, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<JobCurrentUser>().Assign(job.OwnerId);
        var handler = scope.ServiceProvider.GetRequiredService<IRecoverInterruptedDocumentHandler>();

        Result result = await handler.HandleAsync(new RecoverInterruptedDocumentCommand(job.DocumentId), cancellationToken);
        if (result.IsFailure)
        {
            LogNotRecovered(logger, job.DocumentId.Value, result.Errors[0].Code);
        }
    }

    private async Task DeleteOrphanFilesAsync(IReadOnlySet<DocumentId> knownDocuments, CancellationToken cancellationToken)
    {
        foreach (DocumentId storedId in fileStore.ListStoredDocumentIds().Where(id => !knownDocuments.Contains(id)))
        {
            await fileStore.DeleteAsync(storedId, cancellationToken);
            LogOrphanDeleted(logger, storedId.Value);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Document {DocumentId} was not recovered: {ErrorCode}.")]
    private static partial void LogNotRecovered(ILogger logger, Guid documentId, string errorCode);

    [LoggerMessage(Level = LogLevel.Information, Message = "Deleted stored file {DocumentId}: no document refers to it.")]
    private static partial void LogOrphanDeleted(ILogger logger, Guid documentId);
}
