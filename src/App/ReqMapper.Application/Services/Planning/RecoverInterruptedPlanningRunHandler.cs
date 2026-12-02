using PlanningRunId = ReqMapper.Domain.Planning.PlanningRunId;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Handlers.Planning;
using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Application.Contracts.Services.Planning;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Planning;

/// <summary>
/// Handles one run that was still running when the host stopped (ADR 0026). A run started on another
/// version of the workflow cannot use its checkpoint, so it is failed. A run that was already resumed
/// the maximum number of times is failed too. Any other run is queued again: to resume from its
/// checkpoint, or to start over when it never reached one. The status is saved before the job is
/// queued. Runs in the run owner's scope.
/// </summary>
public sealed class RecoverInterruptedPlanningRunHandler(
    IPlanningRunRepository runs,
    IPlanningJobScheduler scheduler,
    IPlanningWorkflow workflow,
    PlanningRunSettings settings,
    TimeProvider timeProvider) : IRecoverInterruptedPlanningRunHandler
{
    private const string TopologyChangedMessage =
        "This run started on an earlier version of the planning workflow and cannot continue. Start a new run.";

    public async Task<Result> HandleAsync(RecoverInterruptedPlanningRunCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        PlanningRun? run = command.RunId == Guid.Empty
            ? null
            : await runs.FindAsync(new PlanningRunId(command.RunId), cancellationToken);
        if (run is null)
        {
            return Result.Failure(PlanningRunErrors.RunNotFound);
        }

        Result recovered = run.TopologyVersion == workflow.TopologyVersion
            ? run.BeginResume(settings.MaxResumeAttempts, timeProvider.GetUtcNow())
            : run.Fail(FailureCode.CheckpointNotResumable.ToString(), TopologyChangedMessage, timeProvider.GetUtcNow());
        if (recovered.IsFailure)
        {
            return recovered;
        }

        await runs.SaveChangesAsync(cancellationToken);

        if (run.Status == PlanningRunStatus.Running)
        {
            await QueueAsync(run, cancellationToken);
        }

        return Result.Success();
    }

    private async Task QueueAsync(PlanningRun run, CancellationToken cancellationToken)
    {
        PlanningJobKind kind = await runs.HasCheckpointAsync(run.Id, cancellationToken)
            ? PlanningJobKind.Resume
            : PlanningJobKind.Start;
        await scheduler.ScheduleAsync(new PlanningJob(run.Id, run.OwnerId, kind), cancellationToken);
    }
}
