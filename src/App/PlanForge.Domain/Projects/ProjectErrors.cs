using PlanForge.Domain.Results;

namespace PlanForge.Domain.Projects;

/// <summary>Every named failure of projects. Validation errors carry a <c>Target</c>.</summary>
public static class ProjectErrors
{
    public const string NameProperty = "Name";
    public const string DurationWeeksProperty = "DurationWeeks";

    // Declared before the properties below: static initialisers run in the order written.
    private static readonly string _durationWeeksMessage =
        $"Enter the duration in whole weeks from {ProjectLimits.MinDurationWeeks} to {ProjectLimits.MaxDurationWeeks}.";

    public static ResultError NameRequired { get; } = new(
        "Projects.NameRequired", "Enter a project name.", ErrorType.Validation, NameProperty);

    public static ResultError NameTooLong { get; } = new(
        "Projects.NameTooLong",
        $"The project name can have at most {ProjectLimits.MaxNameLength} characters.",
        ErrorType.Validation,
        NameProperty);

    public static ResultError DurationWeeksRequired { get; } = new(
        "Projects.DurationWeeksRequired", _durationWeeksMessage, ErrorType.Validation, DurationWeeksProperty);

    public static ResultError DurationWeeksOutOfRange { get; } = new(
        "Projects.DurationWeeksOutOfRange", _durationWeeksMessage, ErrorType.Validation, DurationWeeksProperty);

    public static ResultError ProjectNotFound { get; } = new(
        "Projects.ProjectNotFound", "This project no longer exists.", ErrorType.NotFound);
}
