namespace PlanForge.Application.Models.Plans;

/// <summary>
/// Why a task went to a person (or stayed unassigned when <see cref="MemberId"/> is null).
/// <see cref="SkillGroupingHint"/> is a C#-computed note that an unconfirmed alias group could match the task, or null.
/// </summary>
public sealed record CommentaryExplanationResponse(
    string TaskId,
    Guid? MemberId,
    string? MemberName,
    string Text,
    string? SkillGroupingHint = null);
