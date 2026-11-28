namespace ReqMapper.Application.ResourcePool;

/// <summary>One skill of a team member. The name is the display name as typed.</summary>
public sealed record MemberSkillResponse(string Name, int Proficiency);
