namespace ReqMapper.Application.Models.ResourcePool;

/// <summary>
/// Input for adding a member. An absent weekly capacity means the policy default; absent years mean "not recorded".
/// </summary>
public sealed record AddTeamMemberRequest(
    string Name,
    decimal? WeeklyCapacityHours,
    IReadOnlyList<SkillRequest> Skills,
    int? YearsOfExperience = null);
