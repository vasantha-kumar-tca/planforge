using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Helpers.Planning;

/// <summary>Finds a tracked planning run by the raw IDs from a request, as a <see cref="Result{T}"/>.</summary>
internal static class PlanningRunLookup
{
    /// <summary>A run that belongs to another project is reported as not found, like one that does not exist.</summary>
    public static async Task<Result<PlanningRun>> FindInProjectAsync(
        this IPlanningRunRepository repository,
        Guid projectId,
        Guid runId,
        CancellationToken cancellationToken)
    {
        // An empty GUID cannot be an ID, and nothing can have it.
        if (projectId == Guid.Empty || runId == Guid.Empty)
        {
            return Result.Failure<PlanningRun>(PlanningRunErrors.RunNotFound);
        }

        PlanningRun? run = await repository.FindAsync(new PlanningRunId(runId), cancellationToken);

        return run is null || run.ProjectId.Value != projectId
            ? Result.Failure<PlanningRun>(PlanningRunErrors.RunNotFound)
            : Result.Success(run);
    }
}
