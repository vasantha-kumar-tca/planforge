using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Contracts.Repositories.Plans;
using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Helpers.WhatIf;

/// <summary>Loads the version a What-If message is about, and refuses it with the given error unless it is the latest one.</summary>
public sealed class WhatIfBaseVersionLoader(NextPlanVersionWriter writer, IPlanVersionRepository plans)
{
    public async Task<Result<StoredPlanVersion>> LoadLatestAsync(
        Guid projectId, Guid versionId, ResultError notLatest, CancellationToken cancellationToken)
    {
        Result<StoredPlanVersion> stored = await writer.FindAsync(projectId, versionId, cancellationToken);
        if (stored.IsFailure)
        {
            return stored;
        }

        bool isLatest = await plans.NextNumberAsync(stored.Value.Version.ProjectId, cancellationToken) == stored.Value.Version.Number + 1;

        return isLatest ? stored : Result.Failure<StoredPlanVersion>(notLatest);
    }
}
