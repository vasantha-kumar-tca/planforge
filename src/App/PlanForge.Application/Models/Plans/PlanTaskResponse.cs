namespace PlanForge.Application.Models.Plans;

/// <summary>
/// A task of the plan with who works on it and where it sits in the tree. A task is split when it has more than
/// one assignment; it is unassigned when it has none, and then <paramref name="UnassignedReason"/> says why.
/// <paramref name="Status"/> is the <see cref="PlanTaskStatus"/> name. A pinned task names its person
/// (the name is null when that member was deleted).
/// </summary>
public sealed record PlanTaskResponse(
    string TaskId,
    string Title,
    string Layer,
    string SkillName,
    int MinimumProficiency,
    decimal EstimatedHours,
    IReadOnlyList<string> DependsOn,
    IReadOnlyList<TaskAssignmentResponse> Assignments,
    string? UnassignedReason,
    string StoryId,
    string EpicId,
    string Status,
    Guid? PinnedMemberId,
    string? PinnedMemberName);
