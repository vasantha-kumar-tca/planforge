using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Models.ResourcePool;
using ReqMapper.Application.Services.ResourcePool;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.ResourcePool;

public sealed class UpdateTeamMemberHandlerTests
{
    private readonly ITeamMemberRepository _repository = Substitute.For<ITeamMemberRepository>();
    private readonly UpdateTeamMemberHandler _handler;
    private readonly TeamMember _member = MemberBuilder.Valid("Rahul Mehta", 40m, new SkillEntry("C#", 5));

    public UpdateTeamMemberHandlerTests()
    {
        _repository.FindAsync(_member.Id, Arg.Any<CancellationToken>()).Returns(_member);
        _handler = new UpdateTeamMemberHandler(_repository, TestPolicy.Standard);
    }

    [Fact]
    public async Task Updating_a_member_replaces_name_capacity_and_skills_and_saves()
    {
        var request = new UpdateTeamMemberRequest("Rahul M.", 32m, [new SkillRequest("Azure", 3), new SkillRequest("SQL", 4)]);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(
            new UpdateTeamMemberCommand(_member.Id.Value, request), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Id.ShouldBe(_member.Id.Value);
        result.Value.Name.ShouldBe("Rahul M.");
        result.Value.WeeklyCapacityHours.ShouldBe(32m);
        result.Value.Skills.ShouldBe([new MemberSkillResponse("Azure", 3), new MemberSkillResponse("SQL", 4)]);
        await _repository.Received(1).SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Updating_an_unknown_member_returns_not_found_and_saves_nothing()
    {
        var unknown = MemberId.New();
        var request = new UpdateTeamMemberRequest("Rahul", 40m, [new SkillRequest("C#", 5)]);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(
            new UpdateTeamMemberCommand(unknown.Value, request), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.NotFound);
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Updating_a_member_with_an_empty_id_returns_not_found()
    {
        var request = new UpdateTeamMemberRequest("Rahul", 40m, [new SkillRequest("C#", 5)]);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(
            new UpdateTeamMemberCommand(Guid.Empty, request), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.NotFound);
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Updating_a_member_with_invalid_input_fails_keeps_the_member_and_saves_nothing()
    {
        var request = new UpdateTeamMemberRequest("Rahul", 61m, [new SkillRequest("C#", 5)]);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(
            new UpdateTeamMemberCommand(_member.Id.Value, request), TestContext.Current.CancellationToken);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("ResourcePool.WeeklyCapacityOutOfRange");
        error.Target.ShouldBe("WeeklyCapacityHours");
        _member.WeeklyCapacity.Hours.ShouldBe(40m);
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
