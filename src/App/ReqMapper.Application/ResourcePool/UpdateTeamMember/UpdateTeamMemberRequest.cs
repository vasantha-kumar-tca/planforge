namespace ReqMapper.Application.ResourcePool.UpdateTeamMember;

/// <summary>The new values of a member. Capacity is required: an update replaces everything.</summary>
public sealed record UpdateTeamMemberRequest(
    string Name,
    decimal WeeklyCapacityHours,
    IReadOnlyList<SkillRequest> Skills);
