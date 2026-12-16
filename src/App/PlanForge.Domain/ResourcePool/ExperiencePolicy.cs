namespace PlanForge.Domain.ResourcePool;

/// <summary>
/// The planning-policy value about years of experience. The host reads it from configuration and
/// passes this object to the domain, so the domain holds no maximum of its own.
/// </summary>
public sealed record ExperiencePolicy
{
    /// <exception cref="ArgumentOutOfRangeException">When <paramref name="maximumYears"/> is less than 1.</exception>
    public ExperiencePolicy(int maximumYears)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumYears, 1);
        MaximumYears = maximumYears;
    }

    /// <summary>The most years a member can be given, in total or in one skill.</summary>
    public int MaximumYears { get; }
}
