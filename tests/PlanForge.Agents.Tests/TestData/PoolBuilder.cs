using PlanForge.Agents.Abstractions.Matching;

namespace PlanForge.Agents.Tests.TestData;

/// <summary>
/// Short builders for the pool records, so tests read as the rule they prove. Keys are written as
/// readable names and upper-cased here, the way the host's normaliser produces them.
/// </summary>
internal static class PoolBuilder
{
    public const int MinimumProficiency = 1;

    public static string Key(string skillName) => skillName.ToUpperInvariant();

    public static PoolMemberSkills Member(params (string Skill, int Proficiency)[] skills) =>
        new([.. skills.Select(skill => new SkillLevel(Key(skill.Skill), skill.Proficiency))]);

    public static PoolSkillSnapshot Snapshot(IReadOnlyList<PoolMemberSkills> members, params string[] displayNames) =>
        new(members, [.. displayNames.Select(name => new PoolSkillName(Key(name), name))]);

    public static ConfirmedAliasGroup Group(string canonical, params string[] others) =>
        new(Key(canonical), [Key(canonical), .. others.Select(Key)]);

    public static SkillHolderQuery Query(
        IReadOnlyList<PoolMemberSkills> members,
        IReadOnlyList<ConfirmedAliasGroup> groups,
        int minimumProficiency,
        params string[] skills) =>
        new(members, groups, [.. skills.Select(Key)], minimumProficiency);

    /// <summary>The members of the seeded demo team who hold C#, ASP.NET Core or .NET, plus two who hold none.</summary>
    public static class DemoTeam
    {
        public static readonly PoolMemberSkills Rahul = Member(("C#", 5), ("ASP.NET Core", 5), ("SQL Server", 4));
        public static readonly PoolMemberSkills Tomas = Member(("Test Automation", 5), ("C#", 3));
        public static readonly PoolMemberSkills Priya = Member((".NET", 4), ("C#", 4), ("Azure", 3));
        public static readonly PoolMemberSkills Sofia = Member(("Angular", 5), ("TypeScript", 5));
        public static readonly PoolMemberSkills Mei = Member(("Python", 5), ("PostgreSQL", 3));

        public static IReadOnlyList<PoolMemberSkills> All { get; } = [Rahul, Tomas, Priya, Sofia, Mei];

        public static PoolSkillSnapshot Snapshot { get; } = PoolBuilder.Snapshot(
            All, "C#", "ASP.NET Core", "SQL Server", "Test Automation", ".NET", "Azure", "Angular", "TypeScript", "Python", "PostgreSQL");

        public static ConfirmedAliasGroup DotNetFamily { get; } = Group(".NET", "C#", "ASP.NET Core");
    }
}
