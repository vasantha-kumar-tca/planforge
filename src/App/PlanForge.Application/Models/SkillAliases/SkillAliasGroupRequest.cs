namespace PlanForge.Application.Models.SkillAliases;

/// <summary>
/// The body of "create group" and "edit group": a canonical name and its aliases. A body without
/// <paramref name="Aliases"/> binds to <see langword="null"/>, and the domain reports "add at least one alias".
/// </summary>
public sealed record SkillAliasGroupRequest(string CanonicalName, IReadOnlyList<string>? Aliases);
