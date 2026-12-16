namespace PlanForge.Application.Models.SkillAliases;

/// <summary>Which group to edit (from the route) and with what (from the body).</summary>
public sealed record UpdateSkillAliasGroupCommand(Guid GroupId, SkillAliasGroupRequest Request);
