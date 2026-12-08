using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Helpers.WhatIf;
using ReqMapper.Application.Models.WhatIf;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.WhatIf;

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
