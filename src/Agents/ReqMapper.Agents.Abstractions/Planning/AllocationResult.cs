namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>The outcome of allocating tasks to members.</summary>
/// <param name="Assignments">Who does what, in hours.</param>
/// <param name="Unassigned">Tasks nobody could take.</param>
/// <param name="Loads">The load of every member of the pool.</param>
public sealed record AllocationResult(
    IReadOnlyList<Assignment> Assignments,
    IReadOnlyList<UnassignedTask> Unassigned,
    IReadOnlyList<MemberLoad> Loads);
