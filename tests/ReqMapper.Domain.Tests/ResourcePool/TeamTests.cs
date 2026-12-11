using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Tests.TestData;

namespace ReqMapper.Domain.Tests.ResourcePool;

public sealed class TeamTests
{
    private static readonly UserId _owner = new(Guid.Parse("8b0f8f5e-2c4a-4f53-9d3e-6a1d2b7c9e01"));

    [Fact]
    public void A_new_team_carries_the_owner_and_the_name()
    {
        Team team = Team.Create(_owner, Name("Payments"));

        team.OwnerId.ShouldBe(_owner);
        team.Id.Value.ShouldNotBe(Guid.Empty);
        team.Name.DisplayName.ShouldBe("Payments");
    }

    [Fact]
    public void A_team_without_an_owner_is_a_programmer_error()
    {
        Should.Throw<ArgumentException>(() => Team.Create(default, Name("Payments")));
    }

    [Fact]
    public void Rename_changes_the_name_and_keeps_the_id_and_owner()
    {
        Team team = Team.Create(_owner, Name("Payments"));
        TeamId id = team.Id;

        team.Rename(Name("Billing"));

        team.Name.DisplayName.ShouldBe("Billing");
        team.Id.ShouldBe(id);
        team.OwnerId.ShouldBe(_owner);
    }

    [Fact]
    public void A_new_member_has_no_team()
    {
        TeamMember.Create(_owner, ProfileBuilder.Valid()).TeamId.ShouldBeNull();
    }

    [Fact]
    public void AssignToTeam_moves_the_member_and_null_clears_it()
    {
        TeamMember member = TeamMember.Create(_owner, ProfileBuilder.Valid());
        TeamId first = TeamId.New();
        TeamId second = TeamId.New();

        member.AssignToTeam(first);
        member.TeamId.ShouldBe(first);

        member.AssignToTeam(second);
        member.TeamId.ShouldBe(second);

        member.AssignToTeam(null);
        member.TeamId.ShouldBeNull();
    }

    [Fact]
    public void Update_keeps_the_team()
    {
        TeamMember member = TeamMember.Create(_owner, ProfileBuilder.Valid());
        TeamId team = TeamId.New();
        member.AssignToTeam(team);

        member.Update(ProfileBuilder.Valid("Someone Else", 20m));

        member.TeamId.ShouldBe(team);
    }

    [Fact]
    public void An_empty_team_id_is_rejected()
    {
        Should.Throw<ArgumentException>(() => new TeamId(Guid.Empty));
    }

    private static TeamName Name(string text) => TeamName.Create(text).Value;
}
