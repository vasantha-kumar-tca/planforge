namespace PlanForge.Application.Models.ResourcePool;

/// <summary>
/// Input for adding a member. An absent weekly capacity means the policy default; absent years mean "not recorded"; an absent team ID means no team.
/// </summary>
public sealed record AddTeamMemberRequest(
    string Name,
    decimal? WeeklyCapacityHours,
    IReadOnlyList<SkillRequest> Skills,
    int? YearsOfExperience = null,
    Guid? TeamId = null);
