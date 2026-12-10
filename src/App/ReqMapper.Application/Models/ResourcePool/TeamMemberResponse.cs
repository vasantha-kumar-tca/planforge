namespace ReqMapper.Application.Models.ResourcePool;

/// <summary>A team member as the client sees it. Skills are in the order they were entered.</summary>
public sealed record TeamMemberResponse(
    Guid Id,
    string Name,
    decimal WeeklyCapacityHours,
    int? YearsOfExperience,
    IReadOnlyList<MemberSkillResponse> Skills);
