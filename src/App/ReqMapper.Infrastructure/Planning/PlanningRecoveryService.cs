using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ReqMapper.Application.Planning;
using ReqMapper.Application.Planning.FailPlanningRun;
using ReqMapper.Application.Planning.RecoverInterruptedPlanningRun;
using ReqMapper.Domain.Results;
using ReqMapper.Infrastructure.Ownership;

namespace ReqMapper.Infrastructure.Planning;

/// <summary>
/// When the app starts, picks up the planning runs that were still running when it last stopped
/// (ADR 0026). Each one is recovered in a scope of its owner: back in the queue, or Failed. It runs in
/// <see cref="StartAsync"/> after the database is migrated and before the worker starts, so no request
/// is served half-recovered. A run that cannot be recovered is logged and does not stop the others: an unexpected
/// exception marks that run Failed. Cancellation (the host stopping) is never swallowed.
/// </summary>
public sealed partial class PlanningRecoveryService(
    IServiceScopeFactory scopeFactory,
    ILogger<PlanningRecoveryService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<PlanningRunRef> running;
        await using (AsyncServiceScope queryScope = scopeFactory.CreateAsyncScope())
        {
            var queries = queryScope.ServiceProvider.GetRequiredService<PlanningRecoveryQueries>();
            running = await queries.ListRunningAsync(cancellationToken);
        }

        foreach (PlanningRunRef run in running)
        {
            await RecoverAsync(run, cancellationToken);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task RecoverAsync(PlanningRunRef run, CancellationToken cancellationToken)
    {
        try
        {
            await HandleAsync<RecoverInterruptedPlanningRunHandler>(
                run, handler => handler.HandleAsync(new RecoverInterruptedPlanningRunCommand(run.RunId.Value), cancellationToken));
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Boundary of one run: whatever went wrong must not stop the host or the runs that follow.
            LogRecoveryFailed(logger, exception, run.RunId.Value);
            await FailAsync(run, cancellationToken);
        }
    }

    private async Task FailAsync(PlanningRunRef run, CancellationToken cancellationToken)
    {
        try
        {
            await HandleAsync<FailPlanningRunHandler>(
                run, handler => handler.HandleAsync(new FailPlanningRunCommand(run.RunId.Value), cancellationToken));
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogFailingFailed(logger, exception, run.RunId.Value);
        }
    }

    private async Task HandleAsync<THandler>(PlanningRunRef run, Func<THandler, Task<Result>> handle)
        where THandler : notnull
    {
        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<JobCurrentUser>().Assign(run.OwnerId);

        Result result = await handle(scope.ServiceProvider.GetRequiredService<THandler>());
        if (result.IsFailure)
        {
            LogNotRecovered(logger, run.RunId.Value, result.Errors[0].Code);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Planning run {RunId} was not recovered: {ErrorCode}.")]
    private static partial void LogNotRecovered(ILogger logger, Guid runId, string errorCode);

    [LoggerMessage(Level = LogLevel.Error, Message = "Recovering planning run {RunId} failed unexpectedly; the run is marked failed.")]
    private static partial void LogRecoveryFailed(ILogger logger, Exception exception, Guid runId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Planning run {RunId} could not be marked failed after a failed recovery.")]
    private static partial void LogFailingFailed(ILogger logger, Exception exception, Guid runId);
}
