using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Contracts.Repositories.Plans;
using PlanForge.Application.Helpers.Plans;
using PlanForge.Application.Models.Plans;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.Plans;

/// <summary>
/// Restores an earlier version as a new current one: the new version is a frozen copy of the earlier version's content,
/// team, hours and pins, and nothing is allocated again (ADR 0043). History stays linear, so no version is lost. The
/// commentary and risk review are not copied; they are written on demand for the new version. A project that does not
/// exist or is another owner's is ProjectNotFound; a version it does not have is VersionNotFound. Restoring the current
/// version is RestoreCurrentVersion; a restore from a screen that is not on the latest version is VersionStale. The
/// filter only shapes the answer.
/// </summary>
public sealed class RestorePlanVersionHandler(NextPlanVersionWriter writer, IPlanVersionRepository plans)
{
    public async Task<Result<PlanVersionResponse>> HandleAsync(RestorePlanVersionCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.CurrentVersionId == Guid.Empty)
        {
            return Result.Failure<PlanVersionResponse>(PlanVersionErrors.CurrentVersionRequired);
        }

        Result<PlanBreakdownFilter> filter = PlanFilterRequestValidator.Validate(command.Filter);
        if (filter.IsFailure)
        {
            return Result.Failure<PlanVersionResponse>(filter.Errors);
        }

        Result<StoredPlanVersion> source = await writer.FindAsync(command.ProjectId, command.VersionId, cancellationToken);
        if (source.IsFailure)
        {
            return Result.Failure<PlanVersionResponse>(source.Errors);
        }

        PlanVersion earlier = source.Value.Version;
        if (await plans.NextNumberAsync(new ProjectId(command.ProjectId), cancellationToken) == earlier.Number + 1)
        {
            return Result.Failure<PlanVersionResponse>(PlanVersionErrors.RestoreCurrentVersion(earlier.Number));
        }

        Result<StoredPlanVersion> current = await writer.FindAsync(command.ProjectId, command.CurrentVersionId, cancellationToken);
        if (current.IsFailure)
        {
            return Result.Failure<PlanVersionResponse>(current.Errors);
        }

        return await writer.SaveContentAsync(
            current.Value,
            source.Value.Content,
            (latest, now) => latest.CreateRestoredFrom(earlier, now),
            filter.Value,
            cancellationToken);
    }
}
