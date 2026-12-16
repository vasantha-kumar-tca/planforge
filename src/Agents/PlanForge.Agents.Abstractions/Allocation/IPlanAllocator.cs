using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Abstractions.Allocation;

/// <summary>On-demand, pure allocation of tasks to pool members (ADR 0023). No model is involved.</summary>
public interface IPlanAllocator
{
    /// <summary>Allocates the tasks within the capacity of each member.</summary>
    /// <param name="request">The tasks, pool, policy and project length.</param>
    /// <returns>The assignments, the unassigned tasks and the load of every member.</returns>
    /// <exception cref="ArgumentException">The request is invalid, for example a negative estimate.</exception>
    AllocationResult Allocate(AllocationRequest request);
}
