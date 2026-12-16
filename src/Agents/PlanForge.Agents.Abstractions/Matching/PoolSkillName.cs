namespace PlanForge.Agents.Abstractions.Matching;

/// <summary>A skill the pool holds, as a key and a name a person can read.</summary>
/// <param name="SkillKey">The normalised skill key (see <see cref="ISkillNameNormaliser"/>).</param>
/// <param name="DisplayName">The name as the team wrote it.</param>
public sealed record PoolSkillName(string SkillKey, string DisplayName);
