using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Abstractions.Allocation;

/// <summary>What <see cref="IPlanAllocator"/> needs to allocate tasks.</summary>
/// <param name="Tasks">The tasks to allocate.</param>
/// <param name="Pool">The members and their availability.</param>
/// <param name="Policy">The limits to respect.</param>
/// <param name="ProjectWeeks">The project length in weeks.</param>
/// <param name="Pins">Tasks to give whole to a named member, at most one pin per task. Empty when nothing is pinned.</param>
public sealed record AllocationRequest(
    IReadOnlyList<PlanTask> Tasks,
    PoolAvailability Pool,
    AllocationPolicy Policy,
    int ProjectWeeks,
    IReadOnlyList<TaskPin> Pins);
