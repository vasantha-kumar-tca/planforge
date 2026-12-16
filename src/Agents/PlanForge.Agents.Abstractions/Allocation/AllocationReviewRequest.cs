using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Abstractions.Allocation;

/// <summary>What <see cref="IAllocationReviewer"/> reviews: one plan version and its allocation.</summary>
/// <param name="Epics">The epics of the plan.</param>
/// <param name="Stories">The stories of the plan.</param>
/// <param name="Input">What the allocator was given: tasks (each with its story), pool, policy, project length and the pins in force.</param>
/// <param name="Allocation">What the allocator returned for <paramref name="Input"/>, including the story owners.</param>
public sealed record AllocationReviewRequest(
    IReadOnlyList<PlanEpic> Epics,
    IReadOnlyList<PlanStory> Stories,
    AllocationRequest Input,
    AllocationResult Allocation);
