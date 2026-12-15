using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Contracts.Repositories.Plans;
using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Application.Contracts.Repositories.Projects;
using ReqMapper.Application.Helpers.Projects;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Helpers.Plans;

/// <summary>
/// The shared steps of every edit that makes a new plan version (a changed estimate, a pin, an applied suggestion) and of a restore:
/// find the version to edit, allocate the whole plan again with the stored pool, policy and the given tasks and pins,
/// save the next version and show it through the request's filter. The model is not involved: the allocation is the
/// deterministic allocator, so the same edit always gives the same plan. Epics and stories are kept as they were; the
/// story owners come out of the allocator. The risk thresholds of the version are carried forward (frozen if the version had none), and the new version has no risk review yet: its findings are worked out on read.
/// </summary>
public sealed class NextPlanVersionWriter(
    IProjectRepository projects,
    IPlanVersionRepository plans,
    IPlanningRunRepository planningRuns,
    IPlanAllocator allocator,
    PlanRiskFinder riskFinder,
    PlanVersionPresenter presenter,
    TimeProvider timeProvider)
{
    /// <summary>
    /// The version to edit. A project that does not exist or is another owner's is ProjectNotFound; an existing
    /// project without that version is VersionNotFound.
    /// </summary>
    public async Task<Result<StoredPlanVersion>> FindAsync(Guid projectId, Guid versionId, CancellationToken cancellationToken)
    {
        // Plan versions go with their project, so a missing project must be told apart from a missing version.
        Result<Project> project = await projects.FindAsync(projectId, cancellationToken);
        if (project.IsFailure)
        {
            return Result.Failure<StoredPlanVersion>(project.Errors);
        }

        StoredPlanVersion? stored = projectId == Guid.Empty || versionId == Guid.Empty
            ? null
            : await plans.FindAsync(new ProjectId(projectId), new PlanVersionId(versionId), cancellationToken);

        return stored is null
            ? Result.Failure<StoredPlanVersion>(PlanVersionErrors.VersionNotFound)
            : Result.Success(stored);
    }

    /// <summary>
    /// Allocates the plan again with the given tasks and pins, then saves it as the next version (see
    /// <see cref="SaveContentAsync"/> for the rules). <paramref name="createVersion"/> makes the domain version from the
    /// edited one and the time.
    /// </summary>
    public async Task<Result<PlanVersionResponse>> SaveAsync(
        StoredPlanVersion basedOn,
        IReadOnlyList<PlanTask> tasks,
        IReadOnlyList<TaskPin> pins,
        Func<PlanVersion, DateTimeOffset, PlanVersion> createVersion,
        PlanBreakdownFilter filter,
        CancellationToken cancellationToken)
    {
        Result<PlanVersionResponse>? refused = await RefuseAsync(basedOn, cancellationToken);
        if (refused is not null)
        {
            return refused;
        }

        PlanContent content = basedOn.Content;
        AllocationResult allocation = allocator.Allocate((content with { Pins = pins, Tasks = tasks }).ToAllocationRequest());

        return await AddAsync(
            basedOn, content with { Tasks = tasks, Allocation = allocation, Pins = pins }, createVersion, filter, cancellationToken);
    }

    /// <summary>
    /// Saves <paramref name="content"/> as it is, as the version after <paramref name="basedOn"/>: nothing is allocated here.
    /// Only the latest version can be the base (VersionStale otherwise); when two saves race for the same number, the one
    /// that saves second gets VersionStale too. The new version has no commentary or risk review yet.
    /// </summary>
    public async Task<Result<PlanVersionResponse>> SaveContentAsync(
        StoredPlanVersion basedOn,
        PlanContent content,
        Func<PlanVersion, DateTimeOffset, PlanVersion> createVersion,
        PlanBreakdownFilter filter,
        CancellationToken cancellationToken)
    {
        return await RefuseAsync(basedOn, cancellationToken)
            ?? await AddAsync(basedOn, content, createVersion, filter, cancellationToken);
    }

    /// <summary>
    /// The failure that stops this edit, or <see langword="null"/> when it may go on. A run in progress comes first: the
    /// plan is read-only while it runs, whether or not the version is still the latest.
    /// </summary>
    private async Task<Result<PlanVersionResponse>?> RefuseAsync(StoredPlanVersion basedOn, CancellationToken cancellationToken)
    {
        if (await planningRuns.HasRunningRunAsync(basedOn.Version.ProjectId, cancellationToken))
        {
            return Result.Failure<PlanVersionResponse>(PlanVersionErrors.RunInProgress);
        }

        return await IsStaleAsync(basedOn, cancellationToken)
            ? Result.Failure<PlanVersionResponse>(PlanVersionErrors.VersionStale)
            : null;
    }

    private async Task<Result<PlanVersionResponse>> AddAsync(
        StoredPlanVersion basedOn,
        PlanContent content,
        Func<PlanVersion, DateTimeOffset, PlanVersion> createVersion,
        PlanBreakdownFilter filter,
        CancellationToken cancellationToken)
    {
        var next = new StoredPlanVersion(createVersion(basedOn.Version, timeProvider.GetUtcNow()), riskFinder.WithPolicy(content));

        return await plans.TryAddAsync(next.Version, next.Content, cancellationToken)
            ? Result.Success(await presenter.ViewAsync(next, filter, cancellationToken))
            : Result.Failure<PlanVersionResponse>(PlanVersionErrors.VersionStale);
    }

    private async Task<bool> IsStaleAsync(StoredPlanVersion basedOn, CancellationToken cancellationToken) =>
        await plans.NextNumberAsync(basedOn.Version.ProjectId, cancellationToken) != basedOn.Version.Number + 1;
}
