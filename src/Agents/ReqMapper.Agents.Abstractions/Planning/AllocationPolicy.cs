namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>The limits the allocator works within. The host supplies them from configuration.</summary>
/// <param name="CapacityCeiling">The share of the available hours of a member that may be assigned, for example 0.85.</param>
/// <param name="MinimumSplitHours">The smallest number of hours a split part of a task may have.</param>
/// <param name="MaxTaskHours">The largest estimate a single task may have.</param>
public sealed record AllocationPolicy(decimal CapacityCeiling, decimal MinimumSplitHours, decimal MaxTaskHours);
