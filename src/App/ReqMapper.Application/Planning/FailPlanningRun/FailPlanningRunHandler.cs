using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Results;
using PlanningRunId = ReqMapper.Domain.Planning.PlanningRunId;

namespace ReqMapper.Application.Planning.FailPlanningRun;

/// <summary>
/// Fails a running run whose recovery went wrong for an unexpected reason, so the user sees a result
/// instead of a run that stays "running" and is never picked up. Runs in the run owner's scope.
/// </summary>
public sealed class FailPlanningRunHandler(IPlanningRunRepository runs, TimeProvider timeProvider)
{
    private const string UnexpectedMessage = "Planning could not be resumed after a restart. Start a new run.";

    public async Task<Result> HandleAsync(FailPlanningRunCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        PlanningRun? run = command.RunId == Guid.Empty
            ? null
            : await runs.FindAsync(new PlanningRunId(command.RunId), cancellationToken);
        if (run is null)
        {
            return Result.Failure(PlanningRunErrors.RunNotFound);
        }

        Result failed = run.Fail(FailureCode.Unexpected.ToString(), UnexpectedMessage, timeProvider.GetUtcNow());
        if (failed.IsFailure)
        {
            return failed;
        }

        await runs.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
