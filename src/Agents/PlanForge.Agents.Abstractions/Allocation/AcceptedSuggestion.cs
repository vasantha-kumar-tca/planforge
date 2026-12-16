namespace PlanForge.Agents.Abstractions.Allocation;

/// <summary>A suggestion C# re-ran through the allocator and found to fit capacity and skills.</summary>
/// <param name="SuggestionId">The id C# gave it, <c>SG1</c> to <c>SGn</c>, so it never reads like a story id.</param>
/// <param name="Change">The suggested pins and the model's reason.</param>
/// <param name="HoursChanges">The members whose assigned hours would change.</param>
/// <param name="NewlyAssignedTaskIds">Tasks that were unassigned and would get an assignee.</param>
/// <param name="MovedTasks">Tasks that were assigned and would go to another member, without being pinned by the suggestion.</param>
public sealed record AcceptedSuggestion(
    string SuggestionId,
    SuggestedChange Change,
    IReadOnlyList<MemberHoursChange> HoursChanges,
    IReadOnlyList<string> NewlyAssignedTaskIds,
    IReadOnlyList<MovedTask> MovedTasks);
