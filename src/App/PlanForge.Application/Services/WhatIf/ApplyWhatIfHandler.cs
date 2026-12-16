using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Helpers.Plans;
using PlanForge.Application.Helpers.WhatIf;
using PlanForge.Application.Models.Plans;
using PlanForge.Application.Models.WhatIf;
using PlanForge.Application.Services.Plans;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.WhatIf;

/// <summary>
/// Applies checked changes as the next plan version. The model is not asked again: the changes are checked again against
/// the plan as it is now, edited in, and allocated by the deterministic allocator. If any change fails (or the version is no
/// longer the latest) nothing is saved. A rejected apply returns the failing changes in
/// <see cref="WhatIfApplyResponse.Rejected"/>; the endpoint turns that into <see cref="WhatIfErrors.ChangesRejected"/>.
/// </summary>
public sealed class ApplyWhatIfHandler(WhatIfBaseVersionLoader loader, WhatIfPreviewBuilder builder, NextPlanVersionWriter writer)
{
    public async Task<Result<WhatIfApplyResponse>> HandleAsync(ApplyWhatIfCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<IReadOnlyList<WhatIfChangeRequest>> changes = WhatIfRequestValidator.ValidateChanges(command.Changes);
        if (changes.IsFailure)
        {
            return Result.Failure<WhatIfApplyResponse>(changes.Errors);
        }

        Result<PlanBreakdownFilter> filter = PlanFilterRequestValidator.Validate(command.Filter);
        if (filter.IsFailure)
        {
            return Result.Failure<WhatIfApplyResponse>(filter.Errors);
        }

        Result<StoredPlanVersion> stored = await loader.LoadLatestAsync(
            command.ProjectId, command.VersionId, WhatIfErrors.PreviewStale, cancellationToken);
        if (stored.IsFailure)
        {
            return Result.Failure<WhatIfApplyResponse>(stored.Errors);
        }

        WhatIfEvaluation evaluation = await builder.BuildFromRequestsAsync(stored.Value, changes.Value, cancellationToken);

        if (evaluation.Content is not { } content)
        {
            return Result.Success(new WhatIfApplyResponse(
                null, [.. evaluation.Preview.Changes.Where(change => change.Status != WhatIfChangeStatuses.Ready)]));
        }

        Result<PlanVersionResponse> saved = await writer.SaveContentAsync(
            stored.Value,
            content,
            (current, now) => current.CreateNextWithWhatIf(evaluation.Changes, now),
            filter.Value,
            cancellationToken);

        return saved.IsFailure
            ? Result.Failure<WhatIfApplyResponse>([.. saved.Errors.Select(Translate)])
            : Result.Success(new WhatIfApplyResponse(saved.Value, null));
    }

    // The writer's race answer means the plan moved on while this apply ran, which is a stale preview.
    private static ResultError Translate(ResultError error) =>
        error.Code == PlanVersionErrors.VersionStale.Code ? WhatIfErrors.PreviewStale : error;
}
