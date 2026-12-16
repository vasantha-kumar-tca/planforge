using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PlanForge.Application.Contracts.Handlers.Planning;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Domain.Results;
using PlanForge.Infrastructure.Ownership;
using PlanForge.Infrastructure.Telemetry;

namespace PlanForge.Infrastructure.Planning;

/// <summary>
/// Runs planning jobs one at a time, in the order they were queued. Each job gets its own DI scope
/// whose current user is the run's owner (ADR 0026). The handler records every outcome on the run, so
/// this class only opens the scope and logs. When the host stops, the run is left as it is and startup
/// recovery resumes it next time. An exception the handler could not record ends that job only, so one
/// bad run does not end the queue.
/// </summary>
public sealed partial class PlanningJobWorker(
    ChannelPlanningJobScheduler scheduler,
    IServiceScopeFactory scopeFactory,
    ILogger<PlanningJobWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (PlanningJob job in scheduler.Reader.ReadAllAsync(stoppingToken))
        {
            await RunAsync(job, stoppingToken);
        }
    }

    private async Task RunAsync(PlanningJob job, CancellationToken stoppingToken)
    {
        using Activity? span = AppTelemetry.StartPlanningJob(job.RunId.Value, job.Kind.ToString());

        try
        {
            await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<JobCurrentUser>().Assign(job.OwnerId);
            var handler = scope.ServiceProvider.GetRequiredService<IRunPlanningJobHandler>();

            Result result = await handler.HandleAsync(new RunPlanningJobCommand(job.RunId.Value, job.Kind, job.Decision), stoppingToken);
            if (result.IsFailure)
            {
                LogNotRun(logger, job.RunId.Value, result.Errors[0].Code);
                AppTelemetry.RecordOutcome(span, JobOutcome.NotRun, result.Errors[0].Code);
            }
            else
            {
                AppTelemetry.RecordOutcome(span, JobOutcome.Handled);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host is stopping: the run keeps its checkpoint and startup recovery resumes it.
            LogStopped(logger, job.RunId.Value);
            AppTelemetry.RecordOutcome(span, JobOutcome.Stopped);
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            // Top-level boundary of the worker: the handler already tried to fail the run, and a job that
            // still throws (for example a database outage) must not end the queue. Recovery picks the run up.
            LogUnexpectedFailure(logger, exception, job.RunId.Value);
            AppTelemetry.RecordOutcome(span, JobOutcome.Failed, exception.GetType().Name);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Planning run {RunId} was stopped before it finished.")]
    private static partial void LogStopped(ILogger logger, Guid runId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Planning job for run {RunId} did not run: {ErrorCode}.")]
    private static partial void LogNotRun(ILogger logger, Guid runId, string errorCode);

    [LoggerMessage(Level = LogLevel.Error, Message = "Planning job for run {RunId} failed and could not be recorded; startup recovery will handle the run.")]
    private static partial void LogUnexpectedFailure(ILogger logger, Exception exception, Guid runId);
}
