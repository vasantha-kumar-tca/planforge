namespace PlanForge.Application.Models.Plans;

/// <summary>
/// A story in the plan tree. <paramref name="Owner"/> is null when none of its tasks is assigned.
/// <paramref name="TaskIds"/> name the story's tasks in scope, in task order; they refer to the plan's task list.
/// <paramref name="IsContext"/> marks a story shown only because a task below it matches the filter.
/// </summary>
public sealed record PlanStoryNodeResponse(
    string StoryId,
    string Title,
    string? Description,
    bool IsContext,
    StoryOwnerResponse? Owner,
    PlanRollupResponse Rollup,
    IReadOnlyList<NodePersonResponse> People,
    IReadOnlyList<string> TaskIds);
