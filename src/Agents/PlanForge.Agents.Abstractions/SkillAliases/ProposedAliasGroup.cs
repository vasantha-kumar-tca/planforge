namespace PlanForge.Agents.Abstractions.SkillAliases;

/// <summary>One verified group of skill names that mean the same skill.</summary>
/// <param name="CanonicalName">The name proposed for the group. It may be a name that was not in the request.</param>
/// <param name="AliasNames">The other names of the group, each one a name from the request.</param>
public sealed record ProposedAliasGroup(string CanonicalName, IReadOnlyList<string> AliasNames);
