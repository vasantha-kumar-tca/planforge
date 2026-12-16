namespace PlanForge.Application.Models.ResourcePool;

/// <summary>One skill of a team member. The name is the display name as typed.</summary>
public sealed record MemberSkillResponse(string Name, int Proficiency, int? YearsOfExperience);
