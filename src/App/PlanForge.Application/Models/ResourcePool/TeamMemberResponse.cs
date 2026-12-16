namespace PlanForge.Application.Models.ResourcePool;

/// <summary>A team member as the client sees it. Skills are in the order they were entered; the team is null for no team.</summary>
public sealed record TeamMemberResponse(
    Guid Id,
    string Name,
    decimal WeeklyCapacityHours,
    int? YearsOfExperience,
    IReadOnlyList<MemberSkillResponse> Skills,
    Guid? TeamId = null,
    string? TeamName = null);
