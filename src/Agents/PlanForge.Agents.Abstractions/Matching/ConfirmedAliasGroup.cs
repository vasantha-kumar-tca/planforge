namespace PlanForge.Agents.Abstractions.Matching;

/// <summary>A confirmed set of skill keys that mean the same skill.</summary>
/// <param name="CanonicalKey">The key of the group's canonical skill.</param>
/// <param name="SkillKeys">Every key in the group, including the canonical key.</param>
public sealed record ConfirmedAliasGroup(string CanonicalKey, IReadOnlyList<string> SkillKeys);
