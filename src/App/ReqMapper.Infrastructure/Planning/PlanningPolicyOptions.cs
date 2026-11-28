namespace ReqMapper.Infrastructure.Planning;

/// <summary>
/// The planning policy values from configuration. The defaults are the product's policy
/// (blueprint), used when the setting is absent. Bound from <c>PlanningPolicy</c>.
/// </summary>
public sealed class PlanningPolicyOptions
{
    public const string SectionName = "PlanningPolicy";

    /// <summary>The hours a new team member gets when none are given.</summary>
    public decimal DefaultWeeklyCapacityHours { get; init; } = 40m;

    /// <summary>The most weekly hours a team member can have.</summary>
    public decimal MaximumWeeklyCapacityHours { get; init; } = 60m;
}
