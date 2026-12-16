namespace PlanForge.Domain.ResourcePool;

/// <summary>
/// The planning-policy values about weekly capacity. The host reads them from configuration and
/// passes this object to the domain, so the domain holds no hours of its own.
/// </summary>
public sealed record WeeklyCapacityPolicy
{
    /// <exception cref="ArgumentOutOfRangeException">
    /// Unless <c>0 &lt; defaultHours &lt;= maximumHours</c>, or when a value has more than
    /// <see cref="ResourcePoolLimits.MaxWeeklyCapacityDecimalPlaces"/> decimals (the domain would
    /// reject a default it cannot accept).
    /// </exception>
    public WeeklyCapacityPolicy(decimal defaultHours, decimal maximumHours)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(defaultHours, 0m);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maximumHours, 0m);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(defaultHours, maximumHours);
        RequireAllowedDecimalPlaces(defaultHours, nameof(defaultHours));
        RequireAllowedDecimalPlaces(maximumHours, nameof(maximumHours));

        DefaultHours = defaultHours;
        MaximumHours = maximumHours;
    }

    /// <summary>The hours a new member gets when none are given.</summary>
    public decimal DefaultHours { get; }

    /// <summary>The most hours a member can be given per week.</summary>
    public decimal MaximumHours { get; }

    private static void RequireAllowedDecimalPlaces(decimal hours, string parameterName)
    {
        if (!WeeklyCapacity.HasAllowedDecimalPlaces(hours))
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                hours,
                $"Hours can have at most {ResourcePoolLimits.MaxWeeklyCapacityDecimalPlaces} decimal places.");
        }
    }
}
