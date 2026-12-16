using Microsoft.Extensions.Time.Testing;
using PlanForge.Agents.Abstractions.Allocation;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Contracts.Repositories.Plans;
using PlanForge.Application.Contracts.Repositories.Projects;
using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Application.Helpers.Plans;
using PlanForge.Application.Models.Plans;
using PlanForge.Application.Services.Plans;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Services.Plans;

public sealed class ChangeTaskPinHandlerTests
{
    private static readonly Guid _asha = PlanVersionBuilder.MemberId;
    private static readonly Guid _ben = PlanVersionBuilder.OtherMemberId;

    private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
    private readonly IPlanVersionRepository _plans = Substitute.For<IPlanVersionRepository>();
    private readonly IPlanningRunRepository _runs = Substitute.For<IPlanningRunRepository>();
    private readonly IPlanAllocator _allocator = Substitute.For<IPlanAllocator>();
    private readonly FakeTimeProvider _time = new(ProjectBuilder.Now.AddDays(1));
    private readonly ChangeTaskPinHandler _handler;
    private StoredPlanVersion _stored = PlanVersionBuilder.WithOtherMember(PlanVersionBuilder.First());

    public ChangeTaskPinHandlerTests()
    {
        _projects.FindAsync(_stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(ProjectBuilder.Valid());
        _plans.NextNumberAsync(_stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(2);
        _plans.TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>()).Returns(true);
        _allocator.Allocate(Arg.Any<AllocationRequest>()).Returns(_stored.Content.Allocation);
        UseStored(_stored);
        _handler = new ChangeTaskPinHandler(
            new NextPlanVersionWriter(_projects, _plans, _runs, _allocator, PlanRiskFinderBuilder.Create(), new PlanVersionPresenter(Substitute.For<ITeamMemberRepository>(), FakeSkillAliasGroups.Empty(), _plans, FakePlanningRunScopes.Empty(), PlanRiskFinderBuilder.Create()), _time));
    }

    [Fact]
    public async Task Pinning_a_task_allocates_the_plan_again_with_the_pin_and_saves_the_next_version()
    {
        AllocationRequest? seen = null;
        _allocator.Allocate(Arg.Do<AllocationRequest>(request => seen = request)).Returns(_stored.Content.Allocation);

        Result<PlanVersionResponse> result = await PinAsync("T3", _ben);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Number.ShouldBe(2);
        result.Value.BasedOnVersionNumber.ShouldBe(1);
        result.Value.EstimateChange.ShouldBeNull();
        result.Value.AppliedSuggestionId.ShouldBeNull();
        result.Value.PinChanges.ShouldHaveSingleItem().ShouldBe(new PinChangeResponse("T3", null, null, _ben, null));
        result.Value.Tasks.Single(task => task.TaskId == "T3").PinnedMemberId.ShouldBe(_ben);
        result.Value.Tasks.Single(task => task.TaskId == "T1").PinnedMemberId.ShouldBeNull();
        result.Value.CreatedAt.ShouldBe(_time.GetUtcNow());
        seen.ShouldNotBeNull().Pins.ShouldHaveSingleItem().ShouldBe(new TaskPin("T3", new(_ben)));
        seen.Pool.ShouldBe(_stored.Content.Pool);
        await _plans.Received(1).TryAddAsync(
            Arg.Is<PlanVersion>(version => version.Number == 2 && version.PinChanges!.Count == 1),
            Arg.Is<PlanContent>(content => content.Pins.Count == 1 && content.Epics == _stored.Content.Epics),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Repinning_moves_the_pin_in_one_call_and_leaves_other_pins_alone()
    {
        UseStored(PlanVersionBuilder.WithPins(_stored, ("T3", _asha), ("T2", _asha)));

        Result<PlanVersionResponse> result = await PinAsync("T3", _ben);

        PinChangeResponse change = result.Value.PinChanges.ShouldHaveSingleItem();
        change.ShouldBe(new PinChangeResponse("T3", _asha, null, _ben, null));
        result.Value.Tasks.Single(task => task.TaskId == "T3").PinnedMemberId.ShouldBe(_ben);
        result.Value.Tasks.Single(task => task.TaskId == "T2").PinnedMemberId.ShouldBe(_asha);
    }

    [Fact]
    public async Task Unpinning_removes_the_pin_and_keeps_the_others()
    {
        UseStored(PlanVersionBuilder.WithPins(_stored, ("T3", _asha), ("T2", _ben)));

        Result<PlanVersionResponse> result = await PinAsync("T3", null);

        result.Value.PinChanges.ShouldHaveSingleItem().ShouldBe(new PinChangeResponse("T3", _asha, null, null, null));
        result.Value.Tasks.Single(task => task.TaskId == "T3").PinnedMemberId.ShouldBeNull();
        result.Value.Tasks.Single(task => task.TaskId == "T2").PinnedMemberId.ShouldBe(_ben);
    }

    [Fact]
    public async Task The_story_owners_come_from_the_allocator_of_the_new_version()
    {
        AllocationResult moved = _stored.Content.Allocation with { StoryOwners = [new StoryOwner("S2.1", new(_ben), 5m)] };
        _allocator.Allocate(Arg.Any<AllocationRequest>()).Returns(moved);

        Result<PlanVersionResponse> result = await PinAsync("T3", _ben);

        result.Value.Epics.Single(epic => epic.EpicId == "E2").Stories.Single().Owner.ShouldNotBeNull().MemberId.ShouldBe(_ben);
    }

    [Fact]
    public async Task The_new_version_is_returned_through_the_filter_of_the_command()
    {
        var command = new ChangeTaskPinCommand(
            _stored.Version.ProjectId.Value, _stored.Version.Id.Value, "T3", _ben, new PlanFilterRequest(null, null, null, "Unassigned"));

        Result<PlanVersionResponse> result = await _handler.HandleAsync(command, TestContext.Current.CancellationToken);

        result.Value.Filter.ShouldBe(new PlanFilterResponse(null, null, null, "Unassigned", 1));
        result.Value.Totals.TaskCount.ShouldBe(3);
    }

    [Fact]
    public async Task An_invalid_filter_is_a_validation_error_and_nothing_is_saved()
    {
        var command = new ChangeTaskPinCommand(
            _stored.Version.ProjectId.Value, _stored.Version.Id.Value, "T3", _ben, new PlanFilterRequest(null, null, null, "Done"));

        Result<PlanVersionResponse> result = await _handler.HandleAsync(command, TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("Plans.UnknownTaskStatus");
        await _plans.DidNotReceiveWithAnyArgs().TryAddAsync(default!, default!, TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task A_missing_or_blank_task_id_is_a_validation_error_on_task_id(string? taskId)
    {
        Result<PlanVersionResponse> result = await PinAsync(taskId, _ben);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Type.ShouldBe(ErrorType.Validation);
        error.Target.ShouldBe(PlanVersionErrors.TaskIdProperty);
    }

    [Fact]
    public async Task A_task_the_plan_does_not_have_is_a_bad_request()
    {
        Result<PlanVersionResponse> result = await PinAsync("T99", _ben);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.UnknownTask("T99"));
    }

    [Fact]
    public async Task A_story_owner_cannot_be_pinned_because_only_tasks_have_pins()
    {
        Result<PlanVersionResponse> result = await PinAsync("S1.1", _ben);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.UnknownTask("S1.1"));
    }

    [Fact]
    public async Task A_member_who_is_not_in_the_pool_of_the_version_is_a_bad_request()
    {
        Guid stranger = Guid.NewGuid();

        Result<PlanVersionResponse> result = await PinAsync("T3", stranger);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.UnknownMember(stranger));
    }

    [Fact]
    public async Task Unpinning_a_task_that_is_not_pinned_is_a_validation_error()
    {
        Result<PlanVersionResponse> result = await PinAsync("T3", null);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.TaskNotPinned);
    }

    [Fact]
    public async Task Pinning_a_task_to_the_person_it_is_already_pinned_to_is_a_validation_error()
    {
        UseStored(PlanVersionBuilder.WithPins(_stored, ("T3", _asha)));

        Result<PlanVersionResponse> result = await PinAsync("T3", _asha);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.PinUnchanged);
    }

    [Fact]
    public async Task An_unknown_version_is_not_found()
    {
        Result<PlanVersionResponse> result = await _handler.HandleAsync(
            new ChangeTaskPinCommand(_stored.Version.ProjectId.Value, Guid.NewGuid(), "T3", _ben, PlanFilterRequest.None),
            TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionNotFound);
    }

    [Fact]
    public async Task A_missing_project_is_project_not_found()
    {
        Result<PlanVersionResponse> result = await _handler.HandleAsync(
            new ChangeTaskPinCommand(Guid.NewGuid(), _stored.Version.Id.Value, "T3", _ben, PlanFilterRequest.None),
            TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ProjectErrors.ProjectNotFound);
    }

    [Fact]
    public async Task A_version_that_is_not_the_latest_is_stale()
    {
        _plans.NextNumberAsync(_stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(3);

        Result<PlanVersionResponse> result = await PinAsync("T3", _ben);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionStale);
        _allocator.DidNotReceive().Allocate(Arg.Any<AllocationRequest>());
    }

    [Fact]
    public async Task A_running_run_refuses_the_edit_before_anything_is_allocated_or_saved()
    {
        _runs.HasRunningRunAsync(_stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(true);

        Result<PlanVersionResponse> result = await PinAsync("T3", _ben);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.RunInProgress);
        _allocator.DidNotReceive().Allocate(Arg.Any<AllocationRequest>());
        await _plans.DidNotReceive().TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Losing_the_race_for_the_next_number_is_stale()
    {
        _plans.TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>()).Returns(false);

        Result<PlanVersionResponse> result = await PinAsync("T3", _ben);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionStale);
    }

    private void UseStored(StoredPlanVersion stored)
    {
        _stored = stored;
        _plans.FindAsync(stored.Version.ProjectId, stored.Version.Id, Arg.Any<CancellationToken>()).Returns(stored);
    }

    private Task<Result<PlanVersionResponse>> PinAsync(string? taskId, Guid? memberId) => _handler.HandleAsync(
        new ChangeTaskPinCommand(_stored.Version.ProjectId.Value, _stored.Version.Id.Value, taskId, memberId, PlanFilterRequest.None),
        TestContext.Current.CancellationToken);
}
