using PlanForge.Domain.Results;

namespace PlanForge.Domain.ResourcePool;

/// <summary>
/// The hours a member can work per week: more than 0, at most the policy's maximum, and with at
/// most <see cref="ResourcePoolLimits.MaxWeeklyCapacityDecimalPlaces"/> decimals.
/// </summary>
public sealed record WeeklyCapacity
{
    private WeeklyCapacity(decimal hours) => Hours = hours;

    public decimal Hours { get; }

    /// <summary>
    /// Both rules always run, so one call reports every problem (range first, then precision).
    /// </summary>
    public static Result<WeeklyCapacity> Create(decimal hours, WeeklyCapacityPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);

        List<ResultError> errors = [];
        if (hours <= 0m || hours > policy.MaximumHours)
        {
            errors.Add(ResourcePoolErrors.WeeklyCapacityOutOfRange(policy.MaximumHours));
        }

        if (!HasAllowedDecimalPlaces(hours))
        {
            errors.Add(ResourcePoolErrors.WeeklyCapacityTooPrecise);
        }

        return errors.Count == 0
            ? Result.Success(new WeeklyCapacity(hours))
            : Result.Failure<WeeklyCapacity>(errors);
    }

    /// <summary>
    /// Compares values, not <see cref="decimal.Scale"/>: 37.500 has three digits after the point
    /// but the value of 37.5, so it passes.
    /// </summary>
    public static bool HasAllowedDecimalPlaces(decimal hours) =>
        decimal.Round(hours, ResourcePoolLimits.MaxWeeklyCapacityDecimalPlaces) == hours;
}
