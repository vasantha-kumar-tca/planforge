using Microsoft.Extensions.Time.Testing;
using ReqMapper.Application.Contracts.Repositories.Projects;
using ReqMapper.Application.Contracts.Services.Ownership;
using ReqMapper.Application.Models.Projects;
using ReqMapper.Application.Services.Projects;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.Projects;

public sealed class CreateProjectHandlerTests
{
    private readonly IProjectRepository _repository = Substitute.For<IProjectRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly FakeTimeProvider _time = new(ProjectBuilder.Now);
    private readonly CreateProjectHandler _handler;

    public CreateProjectHandlerTests()
    {
        _currentUser.Id.Returns(ProjectBuilder.Owner);
        _handler = new CreateProjectHandler(_repository, _currentUser, _time);
    }

    [Fact]
    public async Task A_valid_project_is_added_for_the_current_user_and_saved()
    {
        Result<ProjectDetailResponse> result = await _handler.HandleAsync(
            new ProjectRequest("  Billing rewrite ", 12), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Name.ShouldBe("Billing rewrite");
        result.Value.DurationWeeks.ShouldBe(12);
        result.Value.CreatedAt.ShouldBe(ProjectBuilder.Now);
        result.Value.Documents.ShouldBeEmpty();
        _repository.Received(1).Add(Arg.Is<Project>(project =>
            project.OwnerId == ProjectBuilder.Owner && project.Id.Value == result.Value.Id));
        await _repository.Received(1).SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(ProjectLimits.MaxDurationWeeks)]
    public async Task The_duration_limits_are_accepted(int weeks)
    {
        Result<ProjectDetailResponse> result = await _handler.HandleAsync(
            new ProjectRequest("Project", weeks), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(ProjectLimits.MaxDurationWeeks + 1)]
    public async Task A_duration_out_of_range_is_rejected_and_nothing_is_saved(int weeks)
    {
        Result<ProjectDetailResponse> result = await _handler.HandleAsync(
            new ProjectRequest("Project", weeks), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ProjectErrors.DurationWeeksOutOfRange);
        _repository.DidNotReceiveWithAnyArgs().Add(default!);
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_missing_name_and_duration_are_both_reported()
    {
        Result<ProjectDetailResponse> result = await _handler.HandleAsync(
            new ProjectRequest(null, null), TestContext.Current.CancellationToken);

        result.Errors.ShouldBe([ProjectErrors.NameRequired, ProjectErrors.DurationWeeksRequired]);
    }

    [Fact]
    public async Task A_name_over_the_limit_is_rejected()
    {
        Result<ProjectDetailResponse> result = await _handler.HandleAsync(
            new ProjectRequest(new string('a', ProjectLimits.MaxNameLength + 1), 4),
            TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ProjectErrors.NameTooLong);
    }
}
