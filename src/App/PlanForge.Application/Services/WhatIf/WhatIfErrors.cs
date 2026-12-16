using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.WhatIf;

/// <summary>Every named failure of the What-If use cases.</summary>
public static class WhatIfErrors
{
    public const string MessageProperty = "Message";
    public const string ChangesProperty = "Changes";

    public static ResultError VersionNotCurrent { get; } = new(
        "WhatIf.VersionNotCurrent",
        "Rebalance changes can only be tried on the current version. Open the current version and try again.",
        ErrorType.Conflict);

    public static ResultError PreviewStale { get; } = new(
        "WhatIf.PreviewStale",
        "The plan has changed since this preview. Reload it and ask again.",
        ErrorType.Conflict);

    public static ResultError ChangesRejected { get; } = new(
        "WhatIf.ChangesRejected", "Some changes cannot be applied. Nothing was changed.", ErrorType.BadRequest);

    public static ResultError LlmNotConfigured { get; } = new(
        "WhatIf.LlmNotConfigured", "Reading a message needs an AI model, and none is configured.", ErrorType.Unavailable);

    public static ResultError LlmUnavailable { get; } = new(
        "WhatIf.LlmUnavailable", "The AI model did not respond. Try again later.", ErrorType.Unavailable);

    public static ResultError InvalidModelResponse { get; } = new(
        "WhatIf.InvalidModelResponse", "The AI model gave an answer that could not be used. Nothing was changed. Try again.", ErrorType.Unavailable);

    public static ResultError MessageRequired { get; } = new(
        "WhatIf.MessageRequired", "Write the change you want to try.", ErrorType.Validation, MessageProperty);

    public static ResultError MessageTooLong { get; } = new(
        "WhatIf.MessageTooLong",
        $"A message can have at most {WhatIfLimits.MaxMessageLength} characters.",
        ErrorType.Validation,
        MessageProperty);

    public static ResultError ChangesRequired { get; } = new(
        "WhatIf.ChangesRequired", "Send at least one change.", ErrorType.Validation, ChangesProperty);

    public static ResultError TooManyChanges { get; } = new(
        "WhatIf.TooManyChanges", $"A message can have at most {WhatIfLimits.MaxChanges} changes.", ErrorType.Validation, ChangesProperty);

    public static ResultError ChangeInvalid { get; } = new(
        "WhatIf.ChangeInvalid", "A change is missing, has an unknown kind, a field that is too long, or hours or weeks outside the allowed range.", ErrorType.Validation, ChangesProperty);

    public static ResultError LeaveNeedsWeeksOrHours { get; } = new(
        "WhatIf.LeaveNeedsWeeksOrHours", "A leave has either weeks or hours, not both and not neither.", ErrorType.Validation, ChangesProperty);
}
