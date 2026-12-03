using System.Globalization;
using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.Planning;

/// <summary>Every named failure of plan versions. The estimate error is a validation error with a <c>Target</c>.</summary>
public static class PlanVersionErrors
{
    public const string EstimatedHoursProperty = "EstimatedHours";
    public const string TaskIdProperty = "TaskId";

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

    public static ResultError TaskIdRequired { get; } = new(
        "Plans.TaskIdRequired", "Choose the task whose estimate changes.", ErrorType.Validation, TaskIdProperty);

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
