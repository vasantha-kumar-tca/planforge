using PlanForge.Agents.Abstractions.WhatIf;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Helpers.WhatIf;
using PlanForge.Application.Models.WhatIf;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.WhatIf;

/// <summary>
/// Reads one sentence into changes and previews them on the current plan version, saving nothing. The model only reads
/// the sentence (people and task names go in, never IDs); C# resolves the names, checks every change and dry-runs the
/// allocation (<see cref="WhatIfPreviewBuilder"/>). An answer the verifier rejected, an unreachable model or a missing
/// model each have their own error code.
/// </summary>
public sealed class ParseWhatIfHandler(WhatIfBaseVersionLoader loader, WhatIfPreviewBuilder builder, IWhatIfParser parser)
{
    public async Task<Result<WhatIfPreviewResponse>> HandleAsync(ParseWhatIfCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<string> message = WhatIfRequestValidator.ValidateMessage(command.Message);
        if (message.IsFailure)
        {
            return Result.Failure<WhatIfPreviewResponse>(message.Errors);
        }

        Result<StoredPlanVersion> stored = await loader.LoadLatestAsync(
            command.ProjectId, command.VersionId, WhatIfErrors.VersionNotCurrent, cancellationToken);
        if (stored.IsFailure)
        {
            return Result.Failure<WhatIfPreviewResponse>(stored.Errors);
        }

        WhatIfPeople people = await builder.PeopleAsync(stored.Value, cancellationToken);
        WhatIfParse parse = await parser.ParseAsync(RequestFor(message.Value, people, stored.Value), cancellationToken);

        ResultError? failure = ToError(parse.Outcome);
        if (failure is not null)
        {
            return Result.Failure<WhatIfPreviewResponse>(failure);
        }

        List<WhatIfProposedChange> items = [.. parse.Changes.Select(change => WhatIfParseMapper.Map(change, people, stored.Value.Content))];
        WhatIfEvaluation evaluation = await builder.BuildAsync(stored.Value, items, parse.HasUnrecognisedText, cancellationToken);

        return Result.Success(evaluation.Preview);
    }

    private static WhatIfParseRequest RequestFor(string message, WhatIfPeople people, StoredPlanVersion stored) =>
        new(
            message,
            [.. people.All.Select(person => person.Name).Distinct(StringComparer.OrdinalIgnoreCase)],
            [.. stored.Content.Tasks.Select(task => new WhatIfTaskRef(task.TaskId, task.Title))]);

    private static ResultError? ToError(WhatIfParseOutcome outcome) => outcome switch
    {
        WhatIfParseOutcome.Completed => null,
        WhatIfParseOutcome.LlmNotConfigured => WhatIfErrors.LlmNotConfigured,
        WhatIfParseOutcome.LlmUnavailable => WhatIfErrors.LlmUnavailable,
        _ => WhatIfErrors.InvalidModelResponse,
    };
}
