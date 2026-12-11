using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.SkillAliases;
using ReqMapper.Infrastructure.Agents;
using ReqMapper.Infrastructure.Persistence;
using ReqMapper.Infrastructure.Persistence.Repositories;
using ReqMapper.Infrastructure.Tests.Persistence;
using ReqMapper.Infrastructure.Tests.TestData;

using PoolMemberId = ReqMapper.Agents.Abstractions.Matching.MemberId;

namespace ReqMapper.Infrastructure.Tests.Agents;

public sealed class EfResourcePoolSourceTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    private readonly UserId _owner = TestOwners.Fresh();

    [Fact]
    public async Task An_empty_pool_gives_an_empty_snapshot()
    {
        PoolSkillSnapshot snapshot = await SourceFor(_owner).GetSkillSnapshotAsync(null, TestContext.Current.CancellationToken);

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

        PoolSkillSnapshot snapshot = await SourceFor(_owner).GetSkillSnapshotAsync(null, ct);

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

        PoolSkillSnapshot snapshot = await SourceFor(_owner).GetSkillSnapshotAsync(null, TestContext.Current.CancellationToken);

        snapshot.Members.ShouldHaveSingleItem();
        System.Text.Json.JsonSerializer.Serialize(snapshot).ShouldNotContain("Zainab");
    }

    [Fact]
    public async Task Another_owner_sees_nothing_of_this_owners_pool()
    {
        await SaveAsync(MemberBuilder.Valid(_owner));

        PoolSkillSnapshot snapshot = await SourceFor(TestOwners.Fresh()).GetSkillSnapshotAsync(null, TestContext.Current.CancellationToken);

        snapshot.Members.ShouldBeEmpty();
        snapshot.SkillNames.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_empty_pool_has_no_availability()
    {
        PoolAvailability pool = await SourceFor(_owner).GetAvailabilityAsync(null, TestContext.Current.CancellationToken);

        pool.Members.ShouldBeEmpty();
        pool.AliasGroups.ShouldBeEmpty();
    }

    [Fact]
    public async Task Availability_has_each_members_id_skills_and_weekly_capacity_and_no_leave()
    {
        TeamMember asha = MemberBuilder.Valid(_owner, "Asha Rao", 32.5m, new SkillEntry("C#", 5), new SkillEntry("Azure", 3));
        await SaveAsync(asha);

        PoolAvailability pool = await SourceFor(_owner).GetAvailabilityAsync(null, TestContext.Current.CancellationToken);

        MemberAvailability member = pool.Members.ShouldHaveSingleItem();
        member.MemberId.Value.ShouldBe(asha.Id.Value);
        member.WeeklyCapacity.ShouldBe(32.5m);
        member.LeaveHours.ShouldBe(0m);
        member.Skills.Select(skill => skill.Proficiency).Order().ShouldBe([3, 5]);
        member.Skills.Select(skill => skill.SkillKey).ShouldBe(asha.Skills.Select(skill => skill.Name.Key), ignoreOrder: true);
    }

    [Fact]
    public async Task Availability_and_snapshot_carry_total_and_skill_years_and_null_when_not_recorded()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TeamMember recorded = TeamMember.Create(
            _owner, MemberBuilder.ProfileWithYears("Asha Rao", 40m, 8, new SkillEntry(".NET", 4, 5), new SkillEntry("SQL", 3)));
        await SaveAsync(recorded);

        MemberAvailability availability = (await SourceFor(_owner).GetAvailabilityAsync(null, ct)).Members.ShouldHaveSingleItem();
        PoolMemberSkills snapshot = (await SourceFor(_owner).GetSkillSnapshotAsync(null, ct)).Members.ShouldHaveSingleItem();

        availability.YearsOfExperience.ShouldBe(8);
        availability.Skills.Select(skill => (skill.SkillKey, skill.YearsOfExperience)).ShouldBe(
            recorded.Skills.Select(skill => (skill.Name.Key, skill.Name.Key == ".NET" ? (int?)5 : null)), ignoreOrder: true);
        snapshot.Skills.Select(skill => skill.YearsOfExperience).ShouldBe([5, null], ignoreOrder: true);
    }

    [Fact]
    public async Task Availability_has_no_years_for_a_member_without_recorded_years()
    {
        await SaveAsync(MemberBuilder.Valid(_owner));

        MemberAvailability availability = (await SourceFor(_owner).GetAvailabilityAsync(null, TestContext.Current.CancellationToken))
            .Members.ShouldHaveSingleItem();

        availability.YearsOfExperience.ShouldBeNull();
        availability.Skills.ShouldAllBe(skill => skill.YearsOfExperience == null);
    }

    [Fact]
    public async Task Availability_is_ordered_by_member_id_and_carries_no_names()
    {
        await SaveAsync(MemberBuilder.Valid(_owner, "Zainab Okafor"), MemberBuilder.Valid(_owner, "Li Wei"));

        PoolAvailability pool = await SourceFor(_owner).GetAvailabilityAsync(null, TestContext.Current.CancellationToken);

        pool.Members.Select(member => member.MemberId.Value).ShouldBe(pool.Members.Select(member => member.MemberId.Value).Order());
        System.Text.Json.JsonSerializer.Serialize(pool).ShouldNotContain("Zainab");
    }

    [Fact]
    public async Task Availability_carries_the_confirmed_alias_groups()
    {
        await using (ReqMapperDbContext context = database.CreateContext(_owner))
        {
            AliasGroupDefinition definition = AliasGroupDefinition.Create(".NET", ["C#"]).Value;
            context.SkillAliasGroups.Add(SkillAliasGroup.CreateConfirmed(_owner, definition, DateTimeOffset.UnixEpoch));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        PoolAvailability pool = await SourceFor(_owner).GetAvailabilityAsync(null, TestContext.Current.CancellationToken);

        pool.AliasGroups.ShouldHaveSingleItem().CanonicalKey.ShouldBe(".NET");
    }

    [Fact]
    public async Task Another_owner_sees_no_availability_of_this_owners_pool()
    {
        await SaveAsync(MemberBuilder.Valid(_owner));

        PoolAvailability pool = await SourceFor(TestOwners.Fresh()).GetAvailabilityAsync(null, TestContext.Current.CancellationToken);

        pool.Members.ShouldBeEmpty();
    }

    [Fact]
    public async Task Asking_for_some_members_reads_only_those_members()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TeamMember inScope = MemberBuilder.Valid(_owner, "Asha Rao");
        TeamMember outOfScope = MemberBuilder.Valid(_owner, "Li Wei");
        await SaveAsync(inScope, outOfScope);

        PoolSkillSnapshot snapshot = await SourceFor(_owner).GetSkillSnapshotAsync([new PoolMemberId(inScope.Id.Value)], ct);
        PoolAvailability pool = await SourceFor(_owner).GetAvailabilityAsync([new PoolMemberId(inScope.Id.Value)], ct);

        snapshot.Members.ShouldHaveSingleItem();
        pool.Members.ShouldHaveSingleItem().MemberId.Value.ShouldBe(inScope.Id.Value);
    }

    [Fact]
    public async Task A_member_with_no_team_is_not_in_the_pool_of_a_run_scoped_to_teams()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Team team = Team.Create(_owner, TeamName.Create("Platform").Value);
        TeamMember teamed = MemberBuilder.Valid(_owner, "Asha Rao");
        TeamMember loner = MemberBuilder.Valid(_owner, "Li Wei");
        teamed.AssignToTeam(team.Id);
        await using (ReqMapperDbContext setup = database.CreateContext(_owner))
        {
            setup.Teams.Add(team);
            setup.TeamMembers.AddRange(teamed, loner);
            await setup.SaveChangesAsync(ct);
        }

        await using ReqMapperDbContext context = database.CreateContext(_owner);
        IReadOnlyList<TeamMember> teamMembers = await new TeamMemberRepository(context).ListByTeamAsync(team.Id, ct);
        PoolMemberId[] scopedIds = [.. teamMembers.Select(member => new PoolMemberId(member.Id.Value))];

        PoolAvailability pool = await SourceFor(_owner).GetAvailabilityAsync(scopedIds, ct);

        pool.Members.ShouldHaveSingleItem().MemberId.Value.ShouldBe(teamed.Id.Value);
        (await SourceFor(_owner).GetAvailabilityAsync(null, ct)).Members.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Asking_for_no_member_filter_reads_the_whole_pool()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await SaveAsync(MemberBuilder.Valid(_owner, "Asha Rao"), MemberBuilder.Valid(_owner, "Li Wei"));

        (await SourceFor(_owner).GetSkillSnapshotAsync(null, ct)).Members.Count.ShouldBe(2);
        (await SourceFor(_owner).GetAvailabilityAsync(null, ct)).Members.Count.ShouldBe(2);
    }

    [Fact]
    public async Task A_member_id_of_another_owner_reads_nothing()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TeamMember mine = MemberBuilder.Valid(_owner);
        await SaveAsync(mine);

        (await SourceFor(TestOwners.Fresh()).GetSkillSnapshotAsync([new PoolMemberId(mine.Id.Value)], ct)).Members.ShouldBeEmpty();
    }

    private async Task SaveAsync(params TeamMember[] members)
    {
        await using ReqMapperDbContext context = database.CreateContext(_owner);
        context.TeamMembers.AddRange(members);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private EfResourcePoolSource SourceFor(UserId owner) =>
        new(CreateFactory(owner), new EfSkillAliasSource(CreateFactory(owner)));

    private OwnerContextFactory CreateFactory(UserId owner) => new(database.ConnectionString, owner);
}
