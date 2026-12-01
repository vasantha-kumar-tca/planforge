using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Infrastructure.Agents;
using ReqMapper.Infrastructure.Persistence;
using ReqMapper.Infrastructure.Tests.Persistence;
using ReqMapper.Infrastructure.Tests.TestData;

namespace ReqMapper.Infrastructure.Tests.Agents;

public sealed class EfResourcePoolSourceTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    private readonly UserId _owner = TestOwners.Fresh();

    [Fact]
    public async Task An_empty_pool_gives_an_empty_snapshot()
    {
        PoolSkillSnapshot snapshot = await SourceFor(_owner).GetSkillSnapshotAsync(TestContext.Current.CancellationToken);

        snapshot.Members.ShouldBeEmpty();
        snapshot.SkillNames.ShouldBeEmpty();
    }

    [Fact]
    public async Task The_snapshot_has_one_entry_per_member_with_skill_keys_and_proficiency_and_one_name_per_skill_key()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await SaveAsync(
            MemberBuilder.Valid(_owner, "Asha Rao", 40m, new SkillEntry("C#", 5), new SkillEntry("Azure", 3)),
            MemberBuilder.Valid(_owner, "Li Wei", 30m, new SkillEntry("C#", 2)));

        PoolSkillSnapshot snapshot = await SourceFor(_owner).GetSkillSnapshotAsync(ct);

        snapshot.Members.Count.ShouldBe(2);
        snapshot.Members.Select(member => member.Skills.Count).Order().ShouldBe([1, 2]);
        snapshot.Members.SelectMany(member => member.Skills).Select(skill => skill.Proficiency).Order().ShouldBe([2, 3, 5]);
        snapshot.SkillNames.Select(name => name.DisplayName).ShouldBe(["Azure", "C#"]);
        snapshot.SkillNames.Select(name => name.SkillKey).ShouldBe(snapshot.SkillNames.Select(name => name.SkillKey).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task The_snapshot_carries_no_member_names()
    {
        await SaveAsync(MemberBuilder.Valid(_owner, "Zainab Okafor"));

        PoolSkillSnapshot snapshot = await SourceFor(_owner).GetSkillSnapshotAsync(TestContext.Current.CancellationToken);

        snapshot.Members.ShouldHaveSingleItem();
        System.Text.Json.JsonSerializer.Serialize(snapshot).ShouldNotContain("Zainab");
    }

    [Fact]
    public async Task Another_owner_sees_nothing_of_this_owners_pool()
    {
        await SaveAsync(MemberBuilder.Valid(_owner));

        PoolSkillSnapshot snapshot = await SourceFor(TestOwners.Fresh()).GetSkillSnapshotAsync(TestContext.Current.CancellationToken);

        snapshot.Members.ShouldBeEmpty();
        snapshot.SkillNames.ShouldBeEmpty();
    }

    private async Task SaveAsync(params TeamMember[] members)
    {
        await using ReqMapperDbContext context = database.CreateContext(_owner);
        context.TeamMembers.AddRange(members);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private EfResourcePoolSource SourceFor(UserId owner) =>
        new(new OwnerContextFactory(database.ConnectionString, owner));
}
