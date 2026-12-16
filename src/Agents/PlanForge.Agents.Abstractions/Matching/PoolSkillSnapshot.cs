namespace PlanForge.Agents.Abstractions.Matching;

/// <summary>The resource pool's skills at one moment. It carries no names or identities of members.</summary>
/// <param name="Members">The skills of every pool member.</param>
/// <param name="SkillNames">Every distinct skill the pool holds, with a display name.</param>
public sealed record PoolSkillSnapshot(IReadOnlyList<PoolMemberSkills> Members, IReadOnlyList<PoolSkillName> SkillNames);
