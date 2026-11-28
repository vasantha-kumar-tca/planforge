using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.SkillAliases;

namespace ReqMapper.Domain.Tests.TestData;

/// <summary>Builds alias group definitions and groups that are valid, so a test states only what it is about.</summary>
internal static class AliasGroupBuilder
{
    public static readonly DateTimeOffset Now = new(2026, 11, 28, 9, 0, 0, TimeSpan.Zero);

    public static readonly UserId Owner = new(Guid.Parse("8b0f8f5e-2c4a-4f53-9d3e-6a1d2b7c9e01"));

    public static AliasGroupDefinition Definition(string canonical = ".NET", params string[] aliases) =>
        AliasGroupDefinition.Create(canonical, aliases.Length == 0 ? ["C#"] : aliases).Value;

    public static SkillAliasGroup Suggested(string canonical = ".NET", params string[] aliases) =>
        SkillAliasGroup.Suggest(Owner, Definition(canonical, aliases), Now);

    public static SkillAliasGroup Confirmed(string canonical = ".NET", params string[] aliases) =>
        SkillAliasGroup.CreateConfirmed(Owner, Definition(canonical, aliases), Now);

    public static SkillAliasGroup Rejected(string canonical = ".NET", params string[] aliases)
    {
        SkillAliasGroup group = Suggested(canonical, aliases);
        group.Reject(Now);
        return group;
    }
}
