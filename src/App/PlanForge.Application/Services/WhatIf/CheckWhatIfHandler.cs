using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Helpers.WhatIf;
using PlanForge.Application.Models.WhatIf;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.WhatIf;

/// <summary>
/// Checks changes the client already holds against the current plan version and previews them, without the model and
/// without saving. It is what runs after the user chooses which person a name meant.
/// </summary>
public sealed class CheckWhatIfHandler(WhatIfBaseVersionLoader loader, WhatIfPreviewBuilder builder)
{
    public async Task<Result<WhatIfPreviewResponse>> HandleAsync(CheckWhatIfCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<IReadOnlyList<WhatIfChangeRequest>> changes = WhatIfRequestValidator.ValidateChanges(command.Changes);
        if (changes.IsFailure)
        {
            return Result.Failure<WhatIfPreviewResponse>(changes.Errors);
        }

        Result<StoredPlanVersion> stored = await loader.LoadLatestAsync(
            command.ProjectId, command.VersionId, WhatIfErrors.VersionNotCurrent, cancellationToken);
        if (stored.IsFailure)
        {
            return Result.Failure<WhatIfPreviewResponse>(stored.Errors);
        }

        WhatIfEvaluation evaluation = await builder.BuildFromRequestsAsync(stored.Value, changes.Value, cancellationToken);

        return Result.Success(evaluation.Preview);
    }
}
