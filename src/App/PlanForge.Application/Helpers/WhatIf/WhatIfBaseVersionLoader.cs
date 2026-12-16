using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Contracts.Repositories.Plans;
using PlanForge.Application.Helpers.Plans;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Helpers.WhatIf;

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
