using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.ResourcePool;
using PlanForge.Infrastructure.Persistence;
using PlanForge.Infrastructure.Persistence.Repositories;
using PlanForge.Infrastructure.Tests.TestData;

namespace PlanForge.Infrastructure.Tests.Persistence;

public sealed class TeamMemberRepositoryTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    private static readonly string[] _entryOrderSkillNames = ["Zebra", "Azure"];

    // Each test has its own owner, so tests sharing the class database never see each other's rows.
    private readonly UserId _owner = TestOwners.Fresh();

    [Fact]
    public async Task A_saved_member_is_read_back_with_its_skills_in_entry_order()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TeamMember member = MemberBuilder.Valid(
            _owner,
            "Rahul Mehta",
            37.5m,
            new SkillEntry("Zebra", 2),
            new SkillEntry("Azure", 3),
            new SkillEntry("c#", 5),
            new SkillEntry("Angular", 1));
        await Save(member, ct);

        TeamMember? loaded = await Find(member.Id, ct);

        loaded.ShouldNotBeNull();
        loaded.Name.ShouldBe("Rahul Mehta");
        loaded.OwnerId.ShouldBe(_owner);
        loaded.WeeklyCapacity.Hours.ShouldBe(37.5m);
        loaded.Skills.Select(skill => (skill.Name.DisplayName, skill.Proficiency.Value))
            .ShouldBe([("Zebra", 2), ("Azure", 3), ("c#", 5), ("Angular", 1)]);
        loaded.Skills[2].Name.Key.ShouldBe("C#");
    }

    [Fact]
    public async Task Total_and_skill_years_are_stored_and_read_back()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TeamMember member = TeamMember.Create(
            _owner, MemberBuilder.ProfileWithYears("Rahul Mehta", 40m, 8, new SkillEntry(".NET", 4, 5), new SkillEntry("SQL", 3), new SkillEntry("Go", 2, 0)));
        await Save(member, ct);

        TeamMember? loaded = await Find(member.Id, ct);

        loaded.ShouldNotBeNull();
        loaded.YearsOfExperience.ShouldNotBeNull().Value.ShouldBe(8);
        loaded.Skills.Select(skill => skill.YearsOfExperience?.Value).ShouldBe([5, null, 0]);
    }

    [Fact]
    public async Task Years_that_are_not_recorded_are_read_back_as_null()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TeamMember member = MemberBuilder.Valid(_owner, "Alex", 40m, new SkillEntry("C#", 5));
        await Save(member, ct);

        TeamMember? loaded = await Find(member.Id, ct);

        loaded.ShouldNotBeNull().YearsOfExperience.ShouldBeNull();
        loaded.Skills.ShouldHaveSingleItem().YearsOfExperience.ShouldBeNull();
    }

    [Fact]
    public async Task Updating_a_member_without_years_clears_the_stored_years()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TeamMember member = TeamMember.Create(
            _owner, MemberBuilder.ProfileWithYears("Alex", 40m, 8, new SkillEntry("C#", 5, 6)));
        await Save(member, ct);

        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            TeamMember stored = await context.TeamMembers.SingleAsync(candidate => candidate.Id == member.Id, ct);
            stored.Update(MemberBuilder.Profile("Alex", 40m, new SkillEntry("C#", 5)));
            await context.SaveChangesAsync(ct);
        }

        TeamMember? loaded = await Find(member.Id, ct);

        loaded.ShouldNotBeNull().YearsOfExperience.ShouldBeNull();
        loaded.Skills.ShouldHaveSingleItem().YearsOfExperience.ShouldBeNull();
    }

    [Theory]
    [InlineData("37.5")]
    [InlineData("37.25")]
    [InlineData("0.01")]
    public async Task Hours_with_up_to_two_decimals_are_stored_exactly(string hours)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        decimal value = decimal.Parse(hours, CultureInfo.InvariantCulture);
        TeamMember member = MemberBuilder.Valid(_owner, "Alex", value);
        await Save(member, ct);

        TeamMember? loaded = await Find(member.Id, ct);

        loaded.ShouldNotBeNull().WeeklyCapacity.Hours.ShouldBe(value);
    }

    [Fact]
    public async Task The_highest_configurable_maximum_of_168_hours_fits_the_column()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var weekLongPolicy = new WeeklyCapacityPolicy(defaultHours: 40m, maximumHours: 168m);
        TeamMemberProfile profile = TeamMemberProfile.Create(
            "Alex", 168m, null, [new SkillEntry("C#", 5)], weekLongPolicy, TestPolicy.Experience).Value;
        TeamMember member = TeamMember.Create(_owner, profile);
        await Save(member, ct);

        TeamMember? loaded = await Find(member.Id, ct);

        loaded.ShouldNotBeNull().WeeklyCapacity.Hours.ShouldBe(168m);
    }

    [Fact]
    public async Task List_returns_every_member_of_the_owner_with_their_skills_in_entry_order()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await Save(MemberBuilder.Valid(_owner, "Sofia", 40m, new SkillEntry("Zebra", 1), new SkillEntry("Azure", 2)), ct);
        await Save(MemberBuilder.Valid(_owner, "Daniel", 40m, new SkillEntry("Zebra", 1), new SkillEntry("Azure", 2)), ct);

        await using PlanForgeDbContext context = database.CreateContext(_owner);
        IReadOnlyList<TeamMember> members = await new TeamMemberRepository(context).ListAsync(ct);

        members.Select(member => member.Name).Order().ShouldBe(["Daniel", "Sofia"]);
        members.ShouldAllBe(member => member.Skills.Select(skill => skill.Name.DisplayName).SequenceEqual(_entryOrderSkillNames));
    }

    [Fact]
    public async Task An_update_replaces_name_capacity_and_skills_and_removes_the_old_skill_rows()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TeamMember member = MemberBuilder.Valid(
            _owner, "Rahul", 40m, new SkillEntry("C#", 5), new SkillEntry("Azure", 3), new SkillEntry("SQL", 2));
        await Save(member, ct);

        await Update(member.Id, MemberBuilder.Profile("Rahul M.", 32m, new SkillEntry("Azure", 4), new SkillEntry("C#", 5)), ct);

        TeamMember? loaded = await Find(member.Id, ct);
        loaded.ShouldNotBeNull();
        loaded.Name.ShouldBe("Rahul M.");
        loaded.WeeklyCapacity.Hours.ShouldBe(32m);
        loaded.Skills.Select(skill => (skill.Name.DisplayName, skill.Proficiency.Value)).ShouldBe([("Azure", 4), ("C#", 5)]);
        (await CountSkillRows(member.Id, ct)).ShouldBe(2);
    }

    [Fact]
    public async Task An_update_with_the_same_skills_in_a_new_order_keeps_the_new_order()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TeamMember member = MemberBuilder.Valid(_owner, "Rahul", 40m, new SkillEntry("C#", 5), new SkillEntry("Azure", 3));
        await Save(member, ct);

        await Update(member.Id, MemberBuilder.Profile("Rahul", 40m, new SkillEntry("Azure", 3), new SkillEntry("C#", 5)), ct);

        TeamMember? loaded = await Find(member.Id, ct);
        loaded.ShouldNotBeNull();
        loaded.Skills.Select(skill => skill.Name.DisplayName).ShouldBe(["Azure", "C#"]);
    }

    [Fact]
    public async Task Position_counts_the_skills_from_zero_in_entry_order()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TeamMember member = MemberBuilder.Valid(
            _owner, "Rahul", 40m, new SkillEntry("C#", 5), new SkillEntry("Azure", 3), new SkillEntry("SQL", 2));
        await Save(member, ct);
        await Update(member.Id, MemberBuilder.Profile("Rahul", 40m, new SkillEntry("SQL", 2), new SkillEntry("C#", 5)), ct);

        await using PlanForgeDbContext context = database.CreateContext(_owner);
        List<int> positions = await context.Database
            .SqlQuery<int>($"""SELECT "Position" AS "Value" FROM "TeamMemberSkills" WHERE "TeamMemberId" = {member.Id.Value} ORDER BY "Position" """)
            .ToListAsync(ct);

        positions.ShouldBe([0, 1]);
    }

    [Fact]
    public async Task Removing_a_member_removes_its_skill_rows()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TeamMember member = MemberBuilder.Valid(_owner);
        await Save(member, ct);

        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            var repository = new TeamMemberRepository(context);
            TeamMember tracked = (await repository.FindAsync(member.Id, ct)) ?? throw new InvalidOperationException("The member was saved.");
            repository.Remove(tracked);
            await repository.SaveChangesAsync(ct);
        }

        (await Find(member.Id, ct)).ShouldBeNull();
        (await CountSkillRows(member.Id, ct)).ShouldBe(0);
    }

    [Fact]
    public async Task The_database_rejects_the_same_skill_twice_for_one_member_even_when_written_around_the_domain()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TeamMember member = MemberBuilder.Valid(_owner, "Rahul", 40m, new SkillEntry("C#", 5));
        await Save(member, ct);

        await using PlanForgeDbContext context = database.CreateContext(_owner);
        Func<Task> insertDuplicateKey = () => context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO "TeamMemberSkills" ("TeamMemberId", "DisplayName", "Key", "Proficiency", "Position")
            VALUES ({member.Id.Value}, 'c#', 'C#', 1, 99)
            """,
            ct);

        PostgresException error = await insertDuplicateKey.ShouldThrowAsync<PostgresException>();
        error.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
    }

    [Fact]
    public async Task Two_members_with_the_same_name_are_both_kept()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await Save(MemberBuilder.Valid(_owner, "Alex"), ct);
        await Save(MemberBuilder.Valid(_owner, "Alex"), ct);

        await using PlanForgeDbContext context = database.CreateContext(_owner);
        IReadOnlyList<TeamMember> members = await new TeamMemberRepository(context).ListAsync(ct);

        members.Count.ShouldBe(2);
    }

    private async Task Save(TeamMember member, CancellationToken ct)
    {
        await using PlanForgeDbContext context = database.CreateContext(member.OwnerId);
        var repository = new TeamMemberRepository(context);
        repository.Add(member);
        await repository.SaveChangesAsync(ct);
    }

    private async Task Update(MemberId id, TeamMemberProfile profile, CancellationToken ct)
    {
        await using PlanForgeDbContext context = database.CreateContext(_owner);
        var repository = new TeamMemberRepository(context);
        TeamMember tracked = (await repository.FindAsync(id, ct)) ?? throw new InvalidOperationException("The member was saved.");
        tracked.Update(profile);
        await repository.SaveChangesAsync(ct);
    }

    private async Task<TeamMember?> Find(MemberId id, CancellationToken ct)
    {
        await using PlanForgeDbContext context = database.CreateContext(_owner);
        return await new TeamMemberRepository(context).FindAsync(id, ct);
    }

    private async Task<int> CountSkillRows(MemberId id, CancellationToken ct)
    {
        await using PlanForgeDbContext context = database.CreateContext(_owner);
        return await context.Database
            .SqlQuery<int>($"""SELECT COUNT(*)::int AS "Value" FROM "TeamMemberSkills" WHERE "TeamMemberId" = {id.Value}""")
            .SingleAsync(ct);
    }
}
