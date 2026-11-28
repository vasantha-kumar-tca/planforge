namespace ReqMapper.Application.SkillAliases.UpdateSkillAliasGroup;

/// <summary>Which group to edit (from the route) and with what (from the body).</summary>
public sealed record UpdateSkillAliasGroupCommand(Guid GroupId, SkillAliasGroupRequest Request);
