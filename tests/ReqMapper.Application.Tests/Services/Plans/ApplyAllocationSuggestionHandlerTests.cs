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
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.Plans;

public sealed class ApplyAllocationSuggestionHandlerTests
{
    private static readonly Guid _asha = PlanVersionBuilder.MemberId;
    private static readonly Guid _ben = PlanVersionBuilder.OtherMemberId;

    private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
    private readonly IPlanVersionRepository _plans = Substitute.For<IPlanVersionRepository>();
    private readonly IPlanningRunRepository _runs = Substitute.For<IPlanningRunRepository>();
    private readonly IPlanAllocator _allocator = Substitute.For<IPlanAllocator>();
    private readonly FakeTimeProvider _time = new(ProjectBuilder.Now.AddDays(1));
    private readonly ApplyAllocationSuggestionHandler _handler;
    private StoredPlanVersion _stored;

    public ApplyAllocationSuggestionHandlerTests()
    {
        _stored = PlanVersionBuilder.WithPins(PlanVersionBuilder.WithOtherMember(PlanVersionBuilder.First()), ("T2", _asha)) with { Commentary = Review() };
        _projects.FindAsync(_stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(ProjectBuilder.Valid());
        _plans.NextNumberAsync(_stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(2);
        _plans.TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>()).Returns(true);
        _allocator.Allocate(Arg.Any<AllocationRequest>()).Returns(_stored.Content.Allocation);
        UseStored(_stored);
        _handler = new ApplyAllocationSuggestionHandler(
            new NextPlanVersionWriter(_projects, _plans, _runs, _allocator, PlanRiskFinderBuilder.Create(), new PlanVersionPresenter(Substitute.For<ITeamMemberRepository>(), FakeSkillAliasGroups.Empty(), _plans, FakePlanningRunScopes.Empty(), PlanRiskFinderBuilder.Create()), _time));
    }

    [Fact]
    public async Task Applying_a_suggestion_pins_its_tasks_as_one_change_set_and_saves_the_next_version()
    {
        AllocationRequest? seen = null;
        _allocator.Allocate(Arg.Do<AllocationRequest>(request => seen = request)).Returns(_stored.Content.Allocation);

        Result<PlanVersionResponse> result = await ApplyAsync("SG1");

        result.IsSuccess.ShouldBeTrue();
        result.Value.Number.ShouldBe(2);
        result.Value.AppliedSuggestionId.ShouldBe("SG1");
        result.Value.PinChanges.ShouldNotBeNull().Select(change => (change.TaskId, change.FromMemberId, change.ToMemberId))
            .ShouldBe([("T3", (Guid?)null, (Guid?)_ben), ("T2", (Guid?)_asha, (Guid?)_ben)]);
        result.Value.Tasks.Single(task => task.TaskId == "T3").PinnedMemberId.ShouldBe(_ben);
        seen.ShouldNotBeNull().Pins.Select(pin => (pin.TaskId, pin.MemberId.Value)).ShouldBe([("T3", _ben), ("T2", _ben)], ignoreOrder: true);
        await _plans.Received(1).TryAddAsync(
            Arg.Is<PlanVersion>(version => version.AppliedSuggestionId == "SG1"), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_suggested_pin_that_repeats_an_existing_pin_is_not_a_change()
    {
        UseStored(PlanVersionBuilder.WithPins(_stored, ("T2", _ben)));

        Result<PlanVersionResponse> result = await ApplyAsync("SG1");

        result.Value.PinChanges.ShouldHaveSingleItem().TaskId.ShouldBe("T3");
    }

    [Fact]
    public async Task The_new_version_is_returned_through_the_filter_of_the_command()
    {
        var command = new ApplyAllocationSuggestionCommand(
            _stored.Version.ProjectId.Value, _stored.Version.Id.Value, "SG1", new PlanFilterRequest(null, null, null, "Assigned"));

        Result<PlanVersionResponse> result = await _handler.HandleAsync(command, TestContext.Current.CancellationToken);

        result.Value.Filter.ShouldBe(new PlanFilterResponse(null, null, null, "Assigned", 1));
    }

    [Fact]
    public async Task An_invalid_filter_is_rejected_before_anything_is_saved()
    {
        var command = new ApplyAllocationSuggestionCommand(
            _stored.Version.ProjectId.Value, _stored.Version.Id.Value, "SG1", new PlanFilterRequest(null, null, null, "Done"));

        Result<PlanVersionResponse> result = await _handler.HandleAsync(command, TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("Plans.UnknownTaskStatus");
        await _plans.DidNotReceiveWithAnyArgs().TryAddAsync(default!, default!, TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("SG9")]
    [InlineData("sg1")]
    [InlineData("")]
    public async Task An_unknown_suggestion_is_not_found(string suggestionId)
    {
        Result<PlanVersionResponse> result = await ApplyAsync(suggestionId);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.SuggestionNotFound(suggestionId));
    }

    [Fact]
    public async Task A_version_without_commentary_has_no_suggestions_to_apply()
    {
        UseStored(_stored with { Commentary = null });

        Result<PlanVersionResponse> result = await ApplyAsync("SG1");

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.CommentaryNotAvailable);
    }

    [Fact]
    public async Task A_version_that_is_not_the_latest_is_stale()
    {
        _plans.NextNumberAsync(_stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(3);

        Result<PlanVersionResponse> result = await ApplyAsync("SG1");

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionStale);
    }

    [Fact]
    public async Task A_running_run_refuses_the_edit_before_anything_is_allocated_or_saved()
    {
        _runs.HasRunningRunAsync(_stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(true);

        Result<PlanVersionResponse> result = await ApplyAsync("SG1");

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.RunInProgress);
        _allocator.DidNotReceive().Allocate(Arg.Any<AllocationRequest>());
        await _plans.DidNotReceive().TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Losing_the_race_for_the_next_number_is_stale()
    {
        _plans.TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>()).Returns(false);

        Result<PlanVersionResponse> result = await ApplyAsync("SG1");

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionStale);
    }

    [Fact]
    public async Task An_unknown_version_is_not_found()
    {
        Result<PlanVersionResponse> result = await _handler.HandleAsync(
            new ApplyAllocationSuggestionCommand(_stored.Version.ProjectId.Value, Guid.NewGuid(), "SG1", PlanFilterRequest.None),
            TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionNotFound);
    }

    // SG1 pins T3 and T2 to Ben; T2 was pinned to Asha by the user before.
    private static AllocationReview Review() => new(
        [],
        [
            new AcceptedSuggestion(
                "SG1",
                new SuggestedChange([new TaskPin("T3", new(_ben)), new TaskPin("T2", new(_ben))], "Ben has room."),
                [],
                ["T3"],
                []),
        ],
        []);

    private void UseStored(StoredPlanVersion stored)
    {
        _stored = stored;
        _plans.FindAsync(stored.Version.ProjectId, stored.Version.Id, Arg.Any<CancellationToken>()).Returns(stored);
    }

    private Task<Result<PlanVersionResponse>> ApplyAsync(string suggestionId) => _handler.HandleAsync(
        new ApplyAllocationSuggestionCommand(_stored.Version.ProjectId.Value, _stored.Version.Id.Value, suggestionId, PlanFilterRequest.None),
        TestContext.Current.CancellationToken);
}
