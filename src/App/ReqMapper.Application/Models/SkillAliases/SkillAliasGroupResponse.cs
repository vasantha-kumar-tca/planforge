namespace ReqMapper.Application.Models.SkillAliases;

/// <summary>An alias group as callers see it. <paramref name="Status"/> is Suggested, Confirmed or Rejected.</summary>
public sealed record SkillAliasGroupResponse(
    Guid Id, string CanonicalName, IReadOnlyList<string> Aliases, string Status);
