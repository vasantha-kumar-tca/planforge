using PlanForge.Agents.Abstractions.Allocation;

namespace PlanForge.Agents.Allocation;

/// <summary>What <see cref="AllocationSuggestionChecker"/> found out about a set of suggested pins.</summary>
/// <param name="Accepted">Whether the pins fit capacity and skills and change the allocation.</param>
/// <param name="Reason">Why the pins were refused; <see langword="null"/> when accepted.</param>
/// <param name="AffectedTaskId">The task behind the refusal, or <see langword="null"/> when accepted or for <see cref="RejectionReason.NoChange"/>.</param>
/// <param name="HoursChanges">The members whose assigned hours change, in member id order. Empty when refused.</param>
/// <param name="NewlyAssignedTaskIds">Tasks unassigned now that would get an assignee, in task id order. Empty when refused.</param>
/// <param name="MovedTasks">Tasks assigned now that would change hands without being pinned, in task id order. Empty when refused.</param>
internal sealed record SuggestionCheck(
    bool Accepted,
    RejectionReason? Reason,
    string? AffectedTaskId,
    IReadOnlyList<MemberHoursChange> HoursChanges,
    IReadOnlyList<string> NewlyAssignedTaskIds,
    IReadOnlyList<MovedTask> MovedTasks)
{
    public static SuggestionCheck Rejected(RejectionReason reason, string? affectedTaskId) =>
        new(Accepted: false, reason, affectedTaskId, [], [], []);

    public static SuggestionCheck Fits(
        IReadOnlyList<MemberHoursChange> hoursChanges, IReadOnlyList<string> newlyAssignedTaskIds, IReadOnlyList<MovedTask> movedTasks) =>
        new(Accepted: true, Reason: null, AffectedTaskId: null, hoursChanges, newlyAssignedTaskIds, movedTasks);
}
