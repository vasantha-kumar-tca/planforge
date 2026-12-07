namespace ReqMapper.Agents.Abstractions.Risk;

/// <summary>The thresholds of the risk rules. The host supplies them from configuration and freezes them per plan version.</summary>
/// <param name="OverloadThresholdPercent">A member whose assigned hours are at least this share of their available hours is overloaded. Above 0 and at most 100.</param>
/// <param name="BottleneckMinimumDependants">A task with at least this many direct dependants is a bottleneck candidate. At least 1.</param>
public sealed record RiskPolicy(decimal OverloadThresholdPercent, int BottleneckMinimumDependants);
