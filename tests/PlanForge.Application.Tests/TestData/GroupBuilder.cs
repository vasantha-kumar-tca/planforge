using PlanForge.Domain.SkillAliases;

namespace PlanForge.Application.Tests.TestData;

/// <summary>Builds valid alias groups in each status, for tests that are about a use case, not the group rules.</summary>
internal static class GroupBuilder
{
    public static readonly DateTimeOffset CreatedAt = new(2026, 11, 1, 9, 0, 0, TimeSpan.Zero);

    public static AliasGroupDefinition Definition(string canonical, params string[] aliases) =>
        AliasGroupDefinition.Create(canonical, aliases).Value;

    public static SkillAliasGroup Suggested(string canonical, params string[] aliases) =>
        SkillAliasGroup.Suggest(MemberBuilder.Owner, Definition(canonical, aliases), CreatedAt);

    public static SkillAliasGroup Confirmed(string canonical, params string[] aliases) =>
        SkillAliasGroup.CreateConfirmed(MemberBuilder.Owner, Definition(canonical, aliases), CreatedAt);

    public static SkillAliasGroup Rejected(string canonical, params string[] aliases)
    {
        SkillAliasGroup group = Suggested(canonical, aliases);
        group.Reject(CreatedAt);
        return group;
    }
}
