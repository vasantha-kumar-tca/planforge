namespace ReqMapper.Infrastructure.Planning;

/// <summary>
/// The capacity rules of the allocator, from configuration. Bound from <c>Planning:Allocation</c>. A run captures
/// them when it starts and each plan version stores the ones it was made with, so changing them later never
/// changes an existing plan.
/// </summary>
public sealed class AllocationOptions
{
    public const string SectionName = "Planning:Allocation";

    /// <summary>The share of a member's hours that can be planned, above 0 and at most 1 (0.8 keeps 20% as slack).</summary>
    public decimal CapacityCeiling { get; init; }

    /// <summary>The fewest hours of a task one member takes when the task is split between members.</summary>
    public decimal MinimumSplitHours { get; init; }

    /// <summary>The most hours one task may have, in the decomposer's proposal and in an edit by the user.</summary>
    public decimal MaxTaskHours { get; init; }
}
