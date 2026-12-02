using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Application.Contracts.Services.Planning;
using ReqMapper.Application.Helpers.Planning;
using ReqMapper.Application.Models.Planning;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Planning;

/// <summary>
/// Retries a failed run from its last checkpoint. Only a failed run can be retried, and only when
/// <see cref="PlanningRun.CanRetry"/> says its checkpoint still fits the workflow. The run is saved as Running
/// before the job is queued.
/// </summary>
public sealed class RetryPlanningRunHandler(
    IPlanningRunRepository runs,
    IPlanningJobScheduler scheduler,
    IPlanningWorkflow workflow,
    PlanningRunPresenter presenter,
    TimeProvider timeProvider)
{
    public async Task<Result<PlanningRunAccepted>> HandleAsync(RetryPlanningRunCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<PlanningRun> found = await runs.FindInProjectAsync(command.ProjectId, command.RunId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<PlanningRunAccepted>(found.Errors);
        }

        PlanningRun run = found.Value;
        if (run.Status != PlanningRunStatus.Failed)
        {
            return Result.Failure<PlanningRunAccepted>(PlanningRunErrors.RunNotFailed);
        }

        bool hasCheckpoint = await runs.HasCheckpointAsync(run.Id, cancellationToken);
        if (!run.CanRetry(workflow.TopologyVersion, hasCheckpoint))
        {
            return Result.Failure<PlanningRunAccepted>(PlanningRunErrors.RunNotResumable);
        }

        // The one-running-run rule is checked up front; the index behind TrySaveChangesAsync catches a race.
        if (await runs.HasRunningRunAsync(run.ProjectId, cancellationToken))
        {
            return Result.Failure<PlanningRunAccepted>(PlanningRunErrors.RunAlreadyActive);
        }

        Result begun = run.BeginRetry(timeProvider.GetUtcNow());
        if (begun.IsFailure)
        {
            return Result.Failure<PlanningRunAccepted>(begun.Errors);
        }

        if (!await runs.TrySaveChangesAsync(cancellationToken))
        {
            return Result.Failure<PlanningRunAccepted>(PlanningRunErrors.RunAlreadyActive);
        }

        await presenter.PublishAsync(run, cancellationToken);
        await scheduler.ScheduleAsync(new PlanningJob(run.Id, run.OwnerId, PlanningJobKind.Retry), cancellationToken);

        return Result.Success(new PlanningRunAccepted(run.Id.Value));
    }
}
