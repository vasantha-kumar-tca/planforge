using PlanForge.Domain.Results;

namespace PlanForge.Domain.Projects;

/// <summary>
/// The valid description of a project: name and duration in whole weeks. The only way to get one
/// is <see cref="Create"/>, which holds every rule about this data and reports all broken rules
/// at once.
/// </summary>
public sealed record ProjectDetails
{
    private ProjectDetails(string name, int durationWeeks)
    {
        Name = name;
        DurationWeeks = durationWeeks;
    }

    public string Name { get; }

    public int DurationWeeks { get; }

    /// <param name="name">The name; surrounding spaces are removed.</param>
    /// <param name="durationWeeks">The duration; <see langword="null"/> when the caller gave none.</param>
    public static Result<ProjectDetails> Create(string? name, int? durationWeeks)
    {
        var errors = new List<ResultError>();
        string? validName = ValidateName(name, errors);
        int? validWeeks = ValidateDurationWeeks(durationWeeks, errors);

        if (errors.Count > 0 || validName is null || validWeeks is null)
        {
            return Result.Failure<ProjectDetails>(errors);
        }

        return Result.Success(new ProjectDetails(validName, validWeeks.Value));
    }

    private static string? ValidateName(string? name, List<ResultError> errors)
    {
        string trimmed = name?.Trim() ?? string.Empty;

        if (trimmed.Length == 0)
        {
            errors.Add(ProjectErrors.NameRequired);
            return null;
        }

        if (trimmed.Length > ProjectLimits.MaxNameLength)
        {
            errors.Add(ProjectErrors.NameTooLong);
            return null;
        }

        return trimmed;
    }

    private static int? ValidateDurationWeeks(int? durationWeeks, List<ResultError> errors)
    {
        if (durationWeeks is null)
        {
            errors.Add(ProjectErrors.DurationWeeksRequired);
            return null;
        }

        if (durationWeeks < ProjectLimits.MinDurationWeeks || durationWeeks > ProjectLimits.MaxDurationWeeks)
        {
            errors.Add(ProjectErrors.DurationWeeksOutOfRange);
            return null;
        }

        return durationWeeks;
    }
}
