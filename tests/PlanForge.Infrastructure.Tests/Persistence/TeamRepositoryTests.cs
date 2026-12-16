using Microsoft.EntityFrameworkCore;
using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.ResourcePool;
using PlanForge.Infrastructure.Persistence;
using PlanForge.Infrastructure.Persistence.Repositories;
using PlanForge.Infrastructure.Tests.TestData;

namespace PlanForge.Infrastructure.Tests.Persistence;

public sealed class TeamRepositoryTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    private readonly UserId _owner = TestOwners.Fresh();

    [Fact]
    public async Task A_saved_team_is_read_back_with_its_name()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Team team = NewTeam(_owner, "Platform");
        await SaveAsync(_owner, team, ct);

        await using PlanForgeDbContext context = database.CreateContext(_owner);
        Team? loaded = await new TeamRepository(context).FindAsync(team.Id, ct);

        loaded.ShouldNotBeNull();
        loaded.Name.DisplayName.ShouldBe("Platform");
        loaded.OwnerId.ShouldBe(_owner);
    }

    [Fact]
    public async Task Another_owner_cannot_see_the_team()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Team team = NewTeam(_owner, "Platform");
        await SaveAsync(_owner, team, ct);

        await using PlanForgeDbContext other = database.CreateContext(TestOwners.Fresh());
        var repository = new TeamRepository(other);

        (await repository.FindAsync(team.Id, ct)).ShouldBeNull();
        (await repository.ListWithMemberCountsAsync(ct)).ShouldBeEmpty();
    }

    [Fact]
    public async Task The_name_check_ignores_case_and_the_team_being_renamed()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Team team = NewTeam(_owner, "Platform");
        await SaveAsync(_owner, team, ct);

        await using PlanForgeDbContext context = database.CreateContext(_owner);
        var repository = new TeamRepository(context);

        (await repository.NameExistsAsync(TeamName.Create("PLATFORM").Value, null, ct)).ShouldBeTrue();
        (await repository.NameExistsAsync(TeamName.Create("PLATFORM").Value, team.Id, ct)).ShouldBeFalse();
        (await repository.NameExistsAsync(TeamName.Create("Data").Value, null, ct)).ShouldBeFalse();
    }

    [Fact]
    public async Task Teams_are_listed_by_id_in_one_query_and_other_owners_or_unknown_ids_are_missing()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        UserId other = TestOwners.Fresh();
        Team platform = NewTeam(_owner, "Platform");
        Team data = NewTeam(_owner, "Data");
        Team foreign = NewTeam(other, "Foreign");
        await SaveAsync(_owner, platform, ct);
        await SaveAsync(_owner, data, ct);
        await SaveAsync(other, foreign, ct);

        await using PlanForgeDbContext context = database.CreateContext(_owner);
        IReadOnlyList<Team> found = await new TeamRepository(context).ListByIdsAsync([platform.Id, foreign.Id, TeamId.New()], ct);

        found.Select(team => team.Id).ShouldBe([platform.Id]);
    }

    [Fact]
    public async Task A_team_name_whose_key_is_at_the_column_limit_is_saved()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Team team = NewTeam(_owner, new string('a', ResourcePoolLimits.MaxTeamNameLength));

        await SaveAsync(_owner, team, ct);

        await using PlanForgeDbContext context = database.CreateContext(_owner);
        (await new TeamRepository(context).FindAsync(team.Id, ct)).ShouldNotBeNull();
    }

    [Fact]
    public async Task Two_teams_of_one_owner_cannot_share_a_name_in_any_case()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await SaveAsync(_owner, NewTeam(_owner, "Platform"), ct);

        await Should.ThrowAsync<DbUpdateException>(() => SaveAsync(_owner, NewTeam(_owner, "platform"), ct));
    }

    [Fact]
    public async Task Saving_a_team_whose_name_was_taken_meanwhile_reports_it_and_saves_nothing()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await SaveAsync(_owner, NewTeam(_owner, "Platform"), ct);
        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            var repository = new TeamRepository(context);
            repository.Add(NewTeam(_owner, "platform"));

            (await repository.TrySaveChangesAsync(ct)).ShouldBeFalse();
        }

        await using PlanForgeDbContext read = database.CreateContext(_owner);
        (await new TeamRepository(read).ListWithMemberCountsAsync(ct)).ShouldHaveSingleItem().Team.Name.DisplayName.ShouldBe("Platform");
    }

    [Fact]
    public async Task Saving_a_team_with_a_free_name_stores_it()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Team team = NewTeam(_owner, "Platform");
        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            var repository = new TeamRepository(context);
            repository.Add(team);

            (await repository.TrySaveChangesAsync(ct)).ShouldBeTrue();
        }

        await using PlanForgeDbContext read = database.CreateContext(_owner);
        (await new TeamRepository(read).FindAsync(team.Id, ct)).ShouldNotBeNull();
    }

    [Fact]
    public async Task Two_owners_can_use_the_same_team_name()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        UserId other = TestOwners.Fresh();

        await SaveAsync(_owner, NewTeam(_owner, "Platform"), ct);
        await SaveAsync(other, NewTeam(other, "Platform"), ct);

        await using PlanForgeDbContext context = database.CreateContext(other);
        (await new TeamRepository(context).ListWithMemberCountsAsync(ct)).Count.ShouldBe(1);
    }

    [Fact]
    public async Task The_list_counts_the_members_of_each_team()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Team platform = NewTeam(_owner, "Platform");
        Team data = NewTeam(_owner, "Data");
        TeamMember first = MemberBuilder.Valid(_owner, "Asha Rao");
        TeamMember second = MemberBuilder.Valid(_owner, "Li Wei");
        first.AssignToTeam(platform.Id);
        second.AssignToTeam(platform.Id);
        await SaveAsync(_owner, platform, ct);
        await SaveAsync(_owner, data, ct);
        await SaveMembersAsync(_owner, [first, second], ct);

        await using PlanForgeDbContext context = database.CreateContext(_owner);
        IReadOnlyList<TeamWithMemberCount> teams = await new TeamRepository(context).ListWithMemberCountsAsync(ct);

        teams.Single(row => row.Team.Id == platform.Id).MemberCount.ShouldBe(2);
        teams.Single(row => row.Team.Id == data.Id).MemberCount.ShouldBe(0);
        var members = new TeamMemberRepository(context);
        (await members.CountByTeamAsync(platform.Id, ct)).ShouldBe(2);
        (await members.CountByTeamAsync(data.Id, ct)).ShouldBe(0);
    }

    [Fact]
    public async Task Deleting_a_team_keeps_its_members_with_no_team()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Team team = NewTeam(_owner, "Platform");
        TeamMember member = MemberBuilder.Valid(_owner);
        member.AssignToTeam(team.Id);
        await SaveAsync(_owner, team, ct);
        await SaveMembersAsync(_owner, [member], ct);

        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            var repository = new TeamRepository(context);
            Team tracked = (await repository.FindAsync(team.Id, ct)).ShouldNotBeNull();
            repository.Remove(tracked);
            await repository.SaveChangesAsync(ct);
        }

        await using PlanForgeDbContext verify = database.CreateContext(_owner);
        TeamMember kept = await verify.TeamMembers.AsNoTracking().SingleAsync(row => row.Id == member.Id, ct);
        kept.TeamId.ShouldBeNull();
    }

    private static Team NewTeam(UserId owner, string name) => Team.Create(owner, TeamName.Create(name).Value);

    private async Task SaveAsync(UserId owner, Team team, CancellationToken ct)
    {
        await using PlanForgeDbContext context = database.CreateContext(owner);
        context.Teams.Add(team);
        await context.SaveChangesAsync(ct);
    }

    private async Task SaveMembersAsync(UserId owner, TeamMember[] members, CancellationToken ct)
    {
        await using PlanForgeDbContext context = database.CreateContext(owner);
        context.TeamMembers.AddRange(members);
        await context.SaveChangesAsync(ct);
    }
}
