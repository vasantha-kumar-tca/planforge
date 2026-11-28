namespace ReqMapper.Application.SkillAliases.GetPoolSkills;

/// <summary>
/// One row of the skills panel: a confirmed group (with its <paramref name="AliasGroupId"/> and
/// <paramref name="Aliases"/>) or a skill in no confirmed group (no ID, no aliases).
/// </summary>
/// <param name="Name">The group's canonical name, or the skill's name.</param>
/// <param name="HolderCount">How many members hold the skill, a group counting as one skill.</param>
/// <param name="AliasGroupId">The confirmed group's ID, or <see langword="null"/> for an ungrouped skill.</param>
/// <param name="Aliases">The group's aliases by name; empty for an ungrouped skill.</param>
public sealed record PoolSkill(string Name, int HolderCount, Guid? AliasGroupId, IReadOnlyList<string> Aliases);
