namespace ReqMapper.Application.Models.Plans;

/// <summary>The allocation rules a plan version was made with.</summary>
public sealed record AllocationPolicyResponse(decimal CapacityCeiling, decimal MinimumSplitHours, decimal MaxTaskHours);
