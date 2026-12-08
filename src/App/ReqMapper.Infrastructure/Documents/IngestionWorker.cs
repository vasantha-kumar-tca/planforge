using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ReqMapper.Application.Contracts.Handlers.Documents;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Domain.Results;
using ReqMapper.Infrastructure.Ownership;
using ReqMapper.Infrastructure.Telemetry;

namespace ReqMapper.Infrastructure.Documents;

/// <summary>
/// Runs ingestion jobs one at a time, in the order they were scheduled. Each job gets its own DI
/// scope whose current user is the document's owner (ADR 0026). A job stops early when its document
/// is deleted (<see cref="ActiveIngestionJobs"/>). When the host stops, the status is left as it is
/// and startup recovery handles the document next time. An unexpected exception fails only that
/// document, with a message for the user and the detail in the log.
/// </summary>
public sealed partial class IngestionWorker(
    ChannelIngestionJobScheduler scheduler,
    ActiveIngestionJobs activeJobs,
    IServiceScopeFactory scopeFactory,
    ILogger<IngestionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (IngestionJob job in scheduler.Reader.ReadAllAsync(stoppingToken))
        {
            await RunAsync(job, stoppingToken);
        }
    }

    private async Task RunAsync(IngestionJob job, CancellationToken stoppingToken)
    {
        using ActiveIngestionRun run = activeJobs.Begin(job.DocumentId, stoppingToken);
        using Activity? span = AppTelemetry.StartIngestion(job.DocumentId.Value);

        try
        {
            await ProcessAsync(job, span, run.Token);
        }
        catch (OperationCanceledException) when (run.Token.IsCancellationRequested)
        {
            // Deleted while running, or the host is stopping: either way there is nothing left to record.
            LogStopped(logger, job.DocumentId.Value);
            AppTelemetry.RecordOutcome(span, JobOutcome.Stopped);
        }
        catch (DbUpdateConcurrencyException exception) when (!stoppingToken.IsCancellationRequested)
        {
            // A queued document deleted just as its job started: the row vanished under the save. Not a fault.
            LogRowChangedUnderneath(logger, exception, job.DocumentId.Value);
            AppTelemetry.RecordOutcome(span, JobOutcome.Stopped);
            await FailAsync(job, stoppingToken);
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            // Top-level boundary of the worker: one bad document must not end the queue. This includes an
            // OperationCanceledException that is not ours (for example an HTTP or database timeout).
            LogUnexpectedFailure(logger, exception, job.DocumentId.Value);
            AppTelemetry.RecordOutcome(span, JobOutcome.Failed, exception.GetType().Name);
            await FailAsync(job, stoppingToken);
        }
    }

    private async Task ProcessAsync(IngestionJob job, Activity? span, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = StartScopeFor(job);
        var handler = scope.ServiceProvider.GetRequiredService<IProcessRequirementsDocumentHandler>();

        Result result = await handler.HandleAsync(new ProcessRequirementsDocumentCommand(job.DocumentId), cancellationToken);
        if (result.IsFailure)
        {
            LogNotProcessed(logger, job.DocumentId.Value, result.Errors[0].Code);
            AppTelemetry.RecordOutcome(span, JobOutcome.NotRun, result.Errors[0].Code);
        }
        else
        {
            AppTelemetry.RecordOutcome(span, JobOutcome.Handled);
        }
    }

    // After an unexpected exception the document must not stay "in progress" for a user watching it.
    private async Task FailAsync(IngestionJob job, CancellationToken stoppingToken)
    {
        try
        {
            await using AsyncServiceScope scope = StartScopeFor(job);
            var handler = scope.ServiceProvider.GetRequiredService<IFailUnprocessedDocumentHandler>();

            await handler.HandleAsync(new FailUnprocessedDocumentCommand(job.DocumentId), stoppingToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The status stays as it was; the next start recovers the document.
            LogCouldNotFail(logger, exception, job.DocumentId.Value);
        }
    }

    private AsyncServiceScope StartScopeFor(IngestionJob job)
    {
        AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<JobCurrentUser>().Assign(job.OwnerId);
        return scope;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Ingestion of document {DocumentId} was stopped before it finished.")]
    private static partial void LogStopped(ILogger logger, Guid documentId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Document {DocumentId} was not processed: {ErrorCode}.")]
    private static partial void LogNotProcessed(ILogger logger, Guid documentId, string errorCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Document {DocumentId} was deleted or changed while its ingestion started.")]
    private static partial void LogRowChangedUnderneath(ILogger logger, Exception exception, Guid documentId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Ingestion of document {DocumentId} failed unexpectedly.")]
    private static partial void LogUnexpectedFailure(ILogger logger, Exception exception, Guid documentId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not mark document {DocumentId} as failed; startup recovery will handle it.")]
    private static partial void LogCouldNotFail(ILogger logger, Exception exception, Guid documentId);
}
