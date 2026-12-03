using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Contracts.Repositories.Plans;
using ReqMapper.Application.Contracts.Repositories.Projects;
using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Helpers.Projects;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Plans;

/// <summary>
/// Changes one task's hours and allocates the whole plan again, as a new version. The model is not involved: the
/// allocation is the deterministic allocator over the pool and the policy stored with the version, so the same
/// edit always gives the same plan, whatever the team looks like by now. A project that does not exist or is
/// another owner's is ProjectNotFound; an existing project without that version is VersionNotFound. Only the latest version can be edited
/// (VersionStale otherwise); when two edits race for the same number, the one that saves second gets VersionStale
/// too. The edited version stays as it was. The filter only shapes the
/// answer: the new version is shown through it, and a bad filter is a validation error before anything is saved.
/// </summary>
public sealed class ChangeTaskEstimateHandler(
    IProjectRepository projects,
    IPlanVersionRepository plans,
    IPlanAllocator allocator,
    PlanVersionPresenter presenter,
    TimeProvider timeProvider)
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

        // Plan versions go with their project, so a missing project must be told apart from a missing version.
        Result<Project> project = await projects.FindAsync(command.ProjectId, cancellationToken);
        if (project.IsFailure)
        {
            return Result.Failure<PlanVersionResponse>(project.Errors);
        }

        StoredPlanVersion? stored = command.ProjectId == Guid.Empty || command.VersionId == Guid.Empty
            ? null
            : await plans.FindAsync(new ProjectId(command.ProjectId), new PlanVersionId(command.VersionId), cancellationToken);
        if (stored is null)
        {
            return Result.Failure<PlanVersionResponse>(PlanVersionErrors.VersionNotFound);
        }

        Result<EstimateChange> change = Check(command, stored.Content);
        if (change.IsFailure)
        {
            return Result.Failure<PlanVersionResponse>(change.Errors);
        }

        if (await plans.NextNumberAsync(stored.Version.ProjectId, cancellationToken) != stored.Version.Number + 1)
        {
            return Result.Failure<PlanVersionResponse>(PlanVersionErrors.VersionStale);
        }

        return await SaveNextAsync(stored, change.Value, filter.Value, cancellationToken);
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

    private async Task<Result<PlanVersionResponse>> SaveNextAsync(
        StoredPlanVersion stored, EstimateChange change, PlanBreakdownFilter filter, CancellationToken cancellationToken)
    {
        PlanContent content = stored.Content;
        List<PlanTask> tasks =
        [
            .. content.Tasks.Select(task => task.TaskId == change.TaskId ? task with { EstimatedHours = change.ToHours } : task),
        ];
        AllocationResult allocation = allocator.Allocate(new AllocationRequest(tasks, content.Pool, content.Policy, content.ProjectWeeks));

        var next = new StoredPlanVersion(
            stored.Version.CreateNext(change, timeProvider.GetUtcNow()),
            content with { Tasks = tasks, Allocation = allocation });

        return await plans.TryAddAsync(next.Version, next.Content, cancellationToken)
            ? Result.Success(await presenter.ViewAsync(next, filter, cancellationToken))
            : Result.Failure<PlanVersionResponse>(PlanVersionErrors.VersionStale);
    }
}
