namespace PlanForge.Application.Models.ResourcePool;

/// <summary>
/// The new values of a member. Capacity is required: an update replaces everything, so absent years clear
/// the recorded years and the team.
/// </summary>
public sealed record UpdateTeamMemberRequest(
    string Name,
    decimal WeeklyCapacityHours,
    IReadOnlyList<SkillRequest> Skills,
    int? YearsOfExperience = null,
    Guid? TeamId = null);
