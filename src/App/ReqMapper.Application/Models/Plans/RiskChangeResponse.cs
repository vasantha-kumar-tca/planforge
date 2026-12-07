namespace ReqMapper.Application.Models.Plans;

/// <summary>
/// One risk that appears or disappears between two versions. <paramref name="Kind"/> is <c>unassignable</c>,
/// <c>overloaded</c>, <c>busFactor</c> or <c>bottleneck</c>; the other fields name its subject and are null when the kind has none.
/// </summary>
public sealed record RiskChangeResponse(
    string Kind, string? TaskId, string? TaskTitle, Guid? MemberId, string? MemberName, string? SkillName);
