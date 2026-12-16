using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Helpers.Planning;
using PlanForge.Application.Models.Planning;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.Planning;

/// <summary>
/// Returns what the analysis of a run found. NotFound for a run that does not exist (also another owner's
/// or another project's); Conflict until the run has analysed the documents, because it has no result to show.
/// The digest is saved as soon as the analysis ends, so it stays available whatever happens to the run later.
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

        RequirementsDigest? digest = await runs.FindDigestAsync(found.Value.Id, cancellationToken);

        return digest is null
            ? Result.Failure<RequirementsDigestResponse>(PlanningRunErrors.NoEvidenceYet)
            : Result.Success(digest.ToResponse());
    }
}
