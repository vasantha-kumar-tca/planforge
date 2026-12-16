using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Helpers.Plans;
using PlanForge.Application.Models.Plans;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.Plans;

/// <summary>
/// Changes one task's hours and allocates the whole plan again, as a new version. The model is not involved: the
/// allocation is the deterministic allocator over the pool and the policy stored with the version, so the same
/// edit always gives the same plan, whatever the team looks like by now. A project that does not exist or is
/// another owner's is ProjectNotFound; an existing project without that version is VersionNotFound. Only the latest version can be edited
/// (VersionStale otherwise); when two edits race for the same number, the one that saves second gets VersionStale
/// too. The edited version stays as it was. The filter only shapes the
/// answer: the new version is shown through it, and a bad filter is a validation error before anything is saved.
/// </summary>
public sealed class ChangeTaskEstimateHandler(NextPlanVersionWriter writer)
{
    public async Task<Result<PlanVersionResponse>> HandleAsync(ChangeTaskEstimateCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        IReadOnlyList<ResultError> invalid = ChangeTaskEstimateValidator.Validate(command);
        if (invalid.Count > 0)
        {
            return Result.Failure<PlanVersionResponse>(invalid);
        }

        Result<PlanBreakdownFilter> filter = PlanFilterRequestValidator.Validate(command.Filter);
        if (filter.IsFailure)
        {
            return Result.Failure<PlanVersionResponse>(filter.Errors);
        }

        Result<StoredPlanVersion> stored = await writer.FindAsync(command.ProjectId, command.VersionId, cancellationToken);
        if (stored.IsFailure)
        {
            return Result.Failure<PlanVersionResponse>(stored.Errors);
        }

        Result<EstimateChange> change = Check(command, stored.Value.Content);
        if (change.IsFailure)
        {
            return Result.Failure<PlanVersionResponse>(change.Errors);
        }

        List<PlanTask> tasks =
        [
            .. stored.Value.Content.Tasks.Select(task => task.TaskId == change.Value.TaskId ? task with { EstimatedHours = change.Value.ToHours } : task),
        ];

        return await writer.SaveAsync(
            stored.Value,
            tasks,
            stored.Value.Content.Pins,
            (current, now) => current.CreateNext(change.Value, now),
            filter.Value,
            cancellationToken);
    }

    private static Result<EstimateChange> Check(ChangeTaskEstimateCommand command, PlanContent content)
    {
        decimal hours = command.EstimatedHours;
        bool inRange = hours > 0m
            && hours <= content.Policy.MaxTaskHours
            && hours == Math.Round(hours, PlanningRunLimits.MaxEstimateDecimalPlaces);
        if (!inRange)
        {
            return Result.Failure<EstimateChange>(PlanVersionErrors.EstimateOutOfRange(content.Policy.MaxTaskHours));
        }

        string taskId = command.TaskId ?? string.Empty;
        PlanTask? task = content.Tasks.FirstOrDefault(candidate => candidate.TaskId == taskId);
        return task is null
            ? Result.Failure<EstimateChange>(PlanVersionErrors.UnknownTask(taskId))
            : Result.Success(new EstimateChange(task.TaskId, task.EstimatedHours, hours));
    }
}
