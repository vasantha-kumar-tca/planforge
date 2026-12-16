namespace PlanForge.Agents.Abstractions.Matching;

/// <summary>The skills one pool member holds.</summary>
/// <param name="Skills">The member's skills, each with its proficiency.</param>
public sealed record PoolMemberSkills(IReadOnlyList<SkillLevel> Skills);
