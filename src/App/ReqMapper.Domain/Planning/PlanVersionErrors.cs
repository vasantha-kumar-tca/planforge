using System.Globalization;
using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.Planning;

/// <summary>Every named failure of plan versions. The estimate error is a validation error with a <c>Target</c>.</summary>
public static class PlanVersionErrors
{
    public const string EstimatedHoursProperty = "EstimatedHours";
    public const string TaskIdProperty = "TaskId";
    public const string MemberIdProperty = "MemberId";
    public const string FromVersionIdProperty = "FromVersionId";
    public const string ToVersionIdProperty = "ToVersionId";
    public const string CurrentVersionIdProperty = "CurrentVersionId";

    public const string DeckToneProperty = "tone";

    public const string FilterTextProperty = "Q";
    public const string FilterStatusProperty = "Status";

    public static ResultError NoPlanYet { get; } = new(
        "Plans.NoPlanYet", "This project has no plan yet. Run planning first.", ErrorType.NotFound);

    public static ResultError VersionNotFound { get; } = new(
        "Plans.VersionNotFound", "This plan version no longer exists.", ErrorType.NotFound);

    public static ResultError VersionStale { get; } = new(
        "Plans.VersionStale",
        "The plan has changed since you opened it. Reload it and try again.",
        ErrorType.Conflict);

    public static ResultError RunInProgress { get; } = new(
        "Plans.RunInProgress", "A new planning run is in progress. Edit the plan after it ends.", ErrorType.Conflict);

    public static ResultError RestoreCurrentVersion(int number) => new(
        "Plans.RestoreCurrentVersion", $"Version {number} is already the current version.", ErrorType.BadRequest);

    public static ResultError CompareSameVersion { get; } = new(
        "Plans.CompareSameVersion", "Choose two different versions to compare.", ErrorType.BadRequest);

    public static ResultError FromVersionRequired { get; } = new(
        "Plans.FromVersionRequired", "Choose the version to compare from.", ErrorType.Validation, FromVersionIdProperty);

    public static ResultError ToVersionRequired { get; } = new(
        "Plans.ToVersionRequired", "Choose the version to compare to.", ErrorType.Validation, ToVersionIdProperty);

    public static ResultError CurrentVersionRequired { get; } = new(
        "Plans.CurrentVersionRequired", "Say which version you see as current.", ErrorType.Validation, CurrentVersionIdProperty);

    public static ResultError TaskIdRequired { get; } = new(
        "Plans.TaskIdRequired", "Choose the task whose estimate changes.", ErrorType.Validation, TaskIdProperty);

    public static ResultError PinTaskIdRequired { get; } = new(
        "Plans.TaskIdRequired", "Choose the task to pin.", ErrorType.Validation, TaskIdProperty);

    public static ResultError TaskNotPinned { get; } = new(
        "Plans.TaskNotPinned", "This task is not pinned to anyone.", ErrorType.Validation, TaskIdProperty);

    public static ResultError PinUnchanged { get; } = new(
        "Plans.PinUnchanged", "This task is already pinned to that person.", ErrorType.Validation, MemberIdProperty);

    public static ResultError SuggestionNotFound(string suggestionId) => new(
        "Plans.SuggestionNotFound", $"This plan version has no suggestion '{suggestionId}'.", ErrorType.NotFound);

    public static ResultError CommentaryNotAvailable { get; } = new(
        "Plans.CommentaryNotAvailable", "Explanations have not been written for this plan version yet.", ErrorType.NotFound);

    public static ResultError CommentaryLlmNotConfigured { get; } = new(
        "Plans.CommentaryLlmNotConfigured",
        "Explanations need an AI model, and none is configured.",
        ErrorType.Unavailable);

    public static ResultError CommentaryLlmUnavailable { get; } = new(
        "Plans.CommentaryLlmUnavailable", "The AI model did not respond. Try again later.", ErrorType.Unavailable);

    public static ResultError CommentaryInvalid { get; } = new(
        "Plans.CommentaryInvalid", "The AI model gave an answer that could not be used. Try again.", ErrorType.Unavailable);

    public static ResultError RiskReviewLlmNotConfigured { get; } = new(
        "Plans.RiskReviewLlmNotConfigured",
        "Explanations of the risks need an AI model, and none is configured.",
        ErrorType.Unavailable);

    public static ResultError RiskReviewLlmUnavailable { get; } = new(
        "Plans.RiskReviewLlmUnavailable", "The AI model did not respond. Try again later.", ErrorType.Unavailable);

    public static ResultError RiskReviewInvalid { get; } = new(
        "Plans.RiskReviewInvalid", "The AI model gave an answer that could not be used. Try again.", ErrorType.Unavailable);

    public static ResultError DeckToneInvalid { get; } = new(
        "Plans.DeckToneInvalid", "Tone must be executive or technical.", ErrorType.Validation, DeckToneProperty);

    public static ResultError DeckExportNotAvailable { get; } = new(
        "Plans.DeckExportNotAvailable", "Deck export is not available on this server.", ErrorType.Unavailable);

    public static ResultError UnknownMember(Guid memberId) => new(
        "Plans.UnknownMember", $"The team in this plan has no member '{memberId}'.", ErrorType.BadRequest);

    public static ResultError UnknownTask(string taskId) => new(
        "Plans.UnknownTask", $"This plan has no task '{taskId}'.", ErrorType.BadRequest);

    public static ResultError UnknownTaskStatus(string value) => new(
        "Plans.UnknownTaskStatus",
        $"'{value}' is not a task status. Use Assigned, Unassigned or SkillGap.",
        ErrorType.Validation,
        FilterStatusProperty);

    public static ResultError FilterTextTooLong(int maxLength) => new(
        "Plans.FilterTextTooLong",
        $"Search text can have at most {maxLength} characters.",
        ErrorType.Validation,
        FilterTextProperty);

    public static ResultError EstimateOutOfRange(decimal maxHours) => new(
        "Plans.EstimateOutOfRange",
        $"Enter hours above 0 and up to {maxHours.ToString("0.##", CultureInfo.InvariantCulture)}, "
            + $"with at most {PlanningRunLimits.MaxEstimateDecimalPlaces} decimal places.",
        ErrorType.Validation,
        EstimatedHoursProperty);
}
