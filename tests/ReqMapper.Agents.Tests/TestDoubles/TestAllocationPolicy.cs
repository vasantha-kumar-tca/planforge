using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Agents.Tests.TestDoubles;

/// <summary>The allocation policy tests pass to the workflow when the policy does not matter.</summary>
internal static class TestAllocationPolicy
{
    public static AllocationPolicy Default { get; } = new(CapacityCeiling: 0.85m, MinimumSplitHours: 8m, MaxTaskHours: 80m);
}
