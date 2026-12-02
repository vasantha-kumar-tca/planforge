namespace ReqMapper.Application.Models.Plans;

/// <summary>
/// A task of the plan with who works on it. A task is split when it has more than one assignment; it is
/// unassigned when it has none, and then <paramref name="UnassignedReason"/> says why.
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
    string? UnassignedReason);
