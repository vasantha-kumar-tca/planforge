namespace ReqMapper.Application.Models.Plans;

/// <summary>Why a task went to a person (or stayed unassigned when <paramref name="MemberId"/> is null).</summary>
public sealed record CommentaryExplanationResponse(string TaskId, Guid? MemberId, string? MemberName, string Text);
