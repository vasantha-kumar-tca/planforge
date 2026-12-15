using Microsoft.Extensions.Time.Testing;
using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Contracts.Repositories.Plans;
using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Application.Contracts.Repositories.Projects;
using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Application.Services.Plans;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.Plans;

public sealed class ChangeTaskEstimateHandlerTests
{
    private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
    private readonly IPlanVersionRepository _plans = Substitute.For<IPlanVersionRepository>();
    private readonly IPlanningRunRepository _runs = Substitute.For<IPlanningRunRepository>();
    private readonly IPlanAllocator _allocator = Substitute.For<IPlanAllocator>();
    private readonly FakeTimeProvider _time = new(ProjectBuilder.Now.AddDays(1));
    private readonly StoredPlanVersion _stored = PlanVersionBuilder.First();
    private readonly ChangeTaskEstimateHandler _handler;

    public ChangeTaskEstimateHandlerTests()
    {
        _plans.FindAsync(_stored.Version.ProjectId, _stored.Version.Id, Arg.Any<CancellationToken>()).Returns(_stored);
        _plans.NextNumberAsync(_stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(2);
        _plans.TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>()).Returns(true);
        _allocator.Allocate(Arg.Any<AllocationRequest>()).Returns(_stored.Content.Allocation);
        _projects.FindAsync(_stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(ProjectBuilder.Valid());
        _handler = new ChangeTaskEstimateHandler(
            new NextPlanVersionWriter(_projects, _plans, _runs, _allocator, PlanRiskFinderBuilder.Create(), new PlanVersionPresenter(Substitute.For<ITeamMemberRepository>(), FakeSkillAliasGroups.Empty(), _plans, FakePlanningRunScopes.Empty(), PlanRiskFinderBuilder.Create()), _time));
    }

    [Fact]
    public async Task A_new_estimate_allocates_the_plan_again_and_saves_it_as_the_next_version()
    {
        AllocationRequest? seen = null;
        _allocator.Allocate(Arg.Do<AllocationRequest>(request => seen = request)).Returns(_stored.Content.Allocation);

        Result<PlanVersionResponse> result = await ChangeAsync("T1", 30m);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Number.ShouldBe(2);
        result.Value.BasedOnVersionNumber.ShouldBe(1);
        result.Value.EstimateChange.ShouldBe(new EstimateChangeResponse("T1", 20m, 30m));
        result.Value.CreatedAt.ShouldBe(_time.GetUtcNow());
        result.Value.Tasks.Single(task => task.TaskId == "T1").EstimatedHours.ShouldBe(30m);
        result.Value.Tasks.Single(task => task.TaskId == "T2").EstimatedHours.ShouldBe(10m);
        seen.ShouldNotBeNull();
        seen.Tasks.Single(task => task.TaskId == "T1").EstimatedHours.ShouldBe(30m);
        seen.Pool.ShouldBe(_stored.Content.Pool);
        seen.Policy.ShouldBe(_stored.Content.Policy);
        seen.ProjectWeeks.ShouldBe(8);
        await _plans.Received(1).TryAddAsync(
            Arg.Is<PlanVersion>(version => version.Number == 2 && version.BasedOnVersionId == _stored.Version.Id),
            Arg.Any<PlanContent>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_pins_of_the_version_are_kept_by_the_edit()
    {
        StoredPlanVersion pinned = PlanVersionBuilder.WithPins(_stored, ("T3", PlanVersionBuilder.MemberId));
        _plans.FindAsync(pinned.Version.ProjectId, pinned.Version.Id, Arg.Any<CancellationToken>()).Returns(pinned);
        AllocationRequest? seen = null;
        _allocator.Allocate(Arg.Do<AllocationRequest>(request => seen = request)).Returns(_stored.Content.Allocation);

        Result<PlanVersionResponse> result = await ChangeAsync("T1", 30m);

        result.IsSuccess.ShouldBeTrue();
        seen.ShouldNotBeNull().Pins.ShouldHaveSingleItem().TaskId.ShouldBe("T3");
        await _plans.Received(1).TryAddAsync(
            Arg.Any<PlanVersion>(),
            Arg.Is<PlanContent>(content => content.Pins.Count == 1 && content.Pins[0].TaskId == "T3"),
            Arg.Any<CancellationToken>());
        result.Value.Tasks.Single(task => task.TaskId == "T3").PinnedMemberId.ShouldBe(PlanVersionBuilder.MemberId);
    }

    [Fact]
    public async Task The_new_version_freezes_the_risk_thresholds_it_was_made_with_and_reports_fresh_findings()
    {
        Result<PlanVersionResponse> result = await ChangeAsync("T1", 30m);

        await _plans.Received(1).TryAddAsync(
            Arg.Any<PlanVersion>(),
            Arg.Is<PlanContent>(content => content.RiskPolicy == PlanRiskFinderBuilder.Policy),
            Arg.Any<CancellationToken>());
        result.Value.Risks.VersionId.ShouldBe(result.Value.VersionId);
        result.Value.Risks.Policy.ShouldBe(new RiskPolicyResponse(95m, 3));
    }

    [Fact]
    public async Task The_edit_refreshes_the_roll_ups_of_the_story_and_the_epic()
    {
        Result<PlanVersionResponse> result = await ChangeAsync("T1", 30m);

        PlanEpicNodeResponse epic = result.Value.Epics.Single(node => node.EpicId == "E1");
        epic.Rollup.EstimatedHours.ShouldBe(40m);
        epic.Rollup.AssignedHours.ShouldBe(30m);
        epic.Stories.Single().Rollup.AssignedHours.ShouldBe(30m);
        result.Value.Totals.EstimatedHours.ShouldBe(45m);
    }

    [Fact]
    public async Task The_new_version_is_returned_through_the_filter_of_the_command()
    {
        var command = new ChangeTaskEstimateCommand(
            _stored.Version.ProjectId.Value, _stored.Version.Id.Value, "T1", 30m, new PlanFilterRequest(null, null, null, "Assigned"));

        Result<PlanVersionResponse> result = await _handler.HandleAsync(command, TestContext.Current.CancellationToken);

        result.Value.Filter.ShouldBe(new PlanFilterResponse(null, null, null, "Assigned", 1));
        result.Value.Epics.ShouldHaveSingleItem().Rollup.EstimatedHours.ShouldBe(30m);
        result.Value.Totals.TaskCount.ShouldBe(3);
    }

    [Fact]
    public async Task An_invalid_filter_is_a_validation_error_and_nothing_is_saved()
    {
        var command = new ChangeTaskEstimateCommand(
            _stored.Version.ProjectId.Value, _stored.Version.Id.Value, "T1", 30m, new PlanFilterRequest(null, null, null, "Done"));

        Result<PlanVersionResponse> result = await _handler.HandleAsync(command, TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("Plans.UnknownTaskStatus");
        await _plans.DidNotReceive().TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Editing_a_task_to_its_current_hours_still_creates_the_next_version_with_equal_from_and_to_hours()
    {
        Result<PlanVersionResponse> result = await ChangeAsync("T1", 20m);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Number.ShouldBe(2);
        result.Value.EstimateChange.ShouldBe(new EstimateChangeResponse("T1", 20m, 20m));
        await _plans.Received(1).TryAddAsync(
            Arg.Is<PlanVersion>(version => version.Number == 2),
            Arg.Any<PlanContent>(),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(400.01)]
    [InlineData(10.005)]
    public async Task Hours_outside_the_allowed_range_are_a_validation_error_on_estimated_hours(double hours)
    {
        Result<PlanVersionResponse> result = await ChangeAsync("T1", (decimal)hours);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Type.ShouldBe(ErrorType.Validation);
        error.Target.ShouldBe(PlanVersionErrors.EstimatedHoursProperty);
        await _plans.DidNotReceiveWithAnyArgs().TryAddAsync(default!, default!, TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData(400)]
    [InlineData(0.01)]
    [InlineData(12.5)]
    public async Task Hours_at_the_edges_of_the_range_are_accepted(double hours)
    {
        Result<PlanVersionResponse> result = await ChangeAsync("T1", (decimal)hours);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task A_task_the_plan_does_not_have_is_a_bad_request()
    {
        Result<PlanVersionResponse> result = await ChangeAsync("T99", 5m);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.UnknownTask("T99"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_missing_or_blank_task_id_is_a_validation_error_on_task_id(string? taskId)
    {
        Result<PlanVersionResponse> result = await _handler.HandleAsync(
            new ChangeTaskEstimateCommand(_stored.Version.ProjectId.Value, _stored.Version.Id.Value, taskId, 5m, PlanFilterRequest.None),
            TestContext.Current.CancellationToken);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Type.ShouldBe(ErrorType.Validation);
        error.Target.ShouldBe(PlanVersionErrors.TaskIdProperty);
        await _plans.DidNotReceiveWithAnyArgs().TryAddAsync(default!, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task An_unknown_version_is_not_found()
    {
        Result<PlanVersionResponse> result = await _handler.HandleAsync(
            new ChangeTaskEstimateCommand(_stored.Version.ProjectId.Value, Guid.NewGuid(), "T1", 5m, PlanFilterRequest.None),
            TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionNotFound);
    }

    [Fact]
    public async Task A_missing_or_other_owners_project_is_project_not_found_before_any_version_lookup()
    {
        Guid unknownProjectId = Guid.NewGuid();

        Result<PlanVersionResponse> result = await _handler.HandleAsync(
            new ChangeTaskEstimateCommand(unknownProjectId, _stored.Version.Id.Value, "T1", 5m, PlanFilterRequest.None),
            TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ProjectErrors.ProjectNotFound);
        await _plans.DidNotReceiveWithAnyArgs().FindAsync(default, default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_version_that_is_not_the_latest_is_stale()
    {
        _plans.NextNumberAsync(_stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(3);

        Result<PlanVersionResponse> result = await ChangeAsync("T1", 5m);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionStale);
        _allocator.DidNotReceive().Allocate(Arg.Any<AllocationRequest>());
    }

    [Fact]
    public async Task A_running_run_refuses_the_edit_before_anything_is_allocated_or_saved()
    {
        _runs.HasRunningRunAsync(_stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(true);

        Result<PlanVersionResponse> result = await ChangeAsync("T1", 5m);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.RunInProgress);
        _allocator.DidNotReceive().Allocate(Arg.Any<AllocationRequest>());
        await _plans.DidNotReceive().TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Losing_the_race_for_the_next_number_is_stale()
    {
        _plans.TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>()).Returns(false);

        Result<PlanVersionResponse> result = await ChangeAsync("T1", 5m);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionStale);
    }

    private Task<Result<PlanVersionResponse>> ChangeAsync(string taskId, decimal hours) => _handler.HandleAsync(
        new ChangeTaskEstimateCommand(_stored.Version.ProjectId.Value, _stored.Version.Id.Value, taskId, hours, PlanFilterRequest.None),
        TestContext.Current.CancellationToken);
}
