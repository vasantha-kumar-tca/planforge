using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Planning.GetPlanningRunEvidence;

/// <summary>
/// Returns what a completed run found. NotFound for a run that does not exist (also another owner's
/// or another project's); Conflict while the run has not completed, because it has no result to show.
/// </summary>
public sealed class GetPlanningRunEvidenceHandler(IPlanningRunRepository runs)
{
    public async Task<Result<RequirementsDigestResponse>> HandleAsync(
        GetPlanningRunEvidenceQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        Result<PlanningRun> found = await runs.FindInProjectAsync(query.ProjectId, query.RunId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<RequirementsDigestResponse>(found.Errors);
        }

        if (found.Value.Status != PlanningRunStatus.Completed)
        {
            return Result.Failure<RequirementsDigestResponse>(PlanningRunErrors.RunNotCompleted);
        }

        RequirementsDigest? digest = await runs.FindDigestAsync(found.Value.Id, cancellationToken);

        return digest is null
            ? Result.Failure<RequirementsDigestResponse>(PlanningRunErrors.RunNotCompleted)
            : Result.Success(digest.ToResponse());
    }
}
