namespace PlanForge.Infrastructure.Planning;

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

    /// <summary>The most years of experience a member can have, in total or in one skill. From 1 to 100.</summary>
    public int MaximumYearsOfExperience { get; init; } = 50;

    /// <summary>A person whose assigned hours reach this share of their available hours is overloaded. Above 0, at most 100.</summary>
    public decimal OverloadThresholdPercent { get; init; } = 95m;

    /// <summary>A task with at least this many direct dependants can be a bottleneck. At least 1.</summary>
    public int BottleneckMinimumDependants { get; init; } = 3;
}
