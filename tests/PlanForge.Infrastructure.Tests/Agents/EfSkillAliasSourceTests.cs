using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.SkillAliases;
using PlanForge.Infrastructure.Agents;
using PlanForge.Infrastructure.Persistence;
using PlanForge.Infrastructure.Tests.Persistence;
using PlanForge.Infrastructure.Tests.TestData;

namespace PlanForge.Infrastructure.Tests.Agents;

public sealed class EfSkillAliasSourceTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    private static readonly DateTimeOffset _now = new(2026, 11, 28, 10, 0, 0, TimeSpan.Zero);

    private readonly UserId _owner = TestOwners.Fresh();

    [Fact]
    public async Task Only_confirmed_groups_are_returned_and_suggested_and_rejected_ones_are_ignored()
    {
        SkillAliasGroup rejected = SkillAliasGroup.Suggest(_owner, Definition("Kubernetes", "K8s"), _now);
        rejected.Reject(_now).IsSuccess.ShouldBeTrue();
        await SaveAsync(
            SkillAliasGroup.CreateConfirmed(_owner, Definition(".NET", "C#", "ASP.NET Core"), _now),
            SkillAliasGroup.Suggest(_owner, Definition("Postgres", "PostgreSQL"), _now),
            rejected);

        IReadOnlyList<ConfirmedAliasGroup> groups = await SourceFor(_owner).GetConfirmedGroupsAsync(TestContext.Current.CancellationToken);

        ConfirmedAliasGroup group = groups.ShouldHaveSingleItem();
        group.CanonicalKey.ShouldBe(".NET");
        group.SkillKeys.Count.ShouldBe(3);
        group.SkillKeys.ShouldContain("C#");
    }

    [Fact]
    public async Task Groups_are_ordered_by_canonical_key()
    {
        await SaveAsync(
            SkillAliasGroup.CreateConfirmed(_owner, Definition("Zeta", "Z1"), _now),
            SkillAliasGroup.CreateConfirmed(_owner, Definition("Alpha", "A1"), _now));

        IReadOnlyList<ConfirmedAliasGroup> groups = await SourceFor(_owner).GetConfirmedGroupsAsync(TestContext.Current.CancellationToken);

        groups.Select(group => group.CanonicalKey).ShouldBe(groups.Select(group => group.CanonicalKey).Order(StringComparer.Ordinal));
        groups.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Another_owner_sees_none_of_this_owners_groups()
    {
        await SaveAsync(SkillAliasGroup.CreateConfirmed(_owner, Definition(".NET", "C#"), _now));

        IReadOnlyList<ConfirmedAliasGroup> groups = await SourceFor(TestOwners.Fresh()).GetConfirmedGroupsAsync(TestContext.Current.CancellationToken);

        groups.ShouldBeEmpty();
    }

    private static AliasGroupDefinition Definition(string canonical, params string[] aliases) =>
        AliasGroupDefinition.Create(canonical, aliases).Value;

    private async Task SaveAsync(params SkillAliasGroup[] groups)
    {
        await using PlanForgeDbContext context = database.CreateContext(_owner);
        context.SkillAliasGroups.AddRange(groups);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private EfSkillAliasSource SourceFor(UserId owner) =>
        new(new OwnerContextFactory(database.ConnectionString, owner));
}
