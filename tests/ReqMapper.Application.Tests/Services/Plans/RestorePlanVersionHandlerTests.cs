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

public sealed class RestorePlanVersionHandlerTests
{
    private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
    private readonly IPlanVersionRepository _plans = Substitute.For<IPlanVersionRepository>();
    private readonly IPlanningRunRepository _runs = Substitute.For<IPlanningRunRepository>();
    private readonly IPlanAllocator _allocator = Substitute.For<IPlanAllocator>();
    private readonly FakeTimeProvider _time = new(ProjectBuilder.Now.AddDays(1));
    private readonly StoredPlanVersion _first = PlanVersionBuilder.WithPins(
        PlanVersionBuilder.WithOtherMember(PlanVersionBuilder.First()), ("T1", PlanVersionBuilder.MemberId));
    private readonly StoredPlanVersion _second;
    private readonly StoredPlanVersion _third;
    private readonly RestorePlanVersionHandler _handler;
    private PlanVersion? _saved;
    private PlanContent? _savedContent;

    public RestorePlanVersionHandlerTests()
    {
        _second = Edit(_first, new EstimateChange("T1", 20m, 30m), 30m);
        _third = Edit(_second, new EstimateChange("T1", 30m, 40m), 40m);
        _projects.FindAsync(_first.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(ProjectBuilder.Valid());
        _plans.NextNumberAsync(_first.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(4);
        _plans.TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>()).Returns(callInfo =>
        {
            _saved = callInfo.Arg<PlanVersion>();
            _savedContent = callInfo.Arg<PlanContent>();
            _plans.NextNumberAsync(_first.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(_saved.Number + 1);
            return true;
        });
        foreach (StoredPlanVersion stored in new[] { _first, _second, _third })
        {
            _plans.FindAsync(stored.Version.ProjectId, stored.Version.Id, Arg.Any<CancellationToken>()).Returns(stored);
        }

        PlanRiskFinder finder = PlanRiskFinderBuilder.Create();
        _handler = new RestorePlanVersionHandler(
            new NextPlanVersionWriter(
                _projects, _plans, _runs, _allocator, finder, new PlanVersionPresenter(Substitute.For<ITeamMemberRepository>(), FakeSkillAliasGroups.Empty(), _plans, FakePlanningRunScopes.Empty(), finder), _time),
            _plans);
    }

    [Fact]
    public async Task Restoring_version_one_while_three_is_current_saves_version_four_with_version_ones_content()
    {
        Result<PlanVersionResponse> result = await RestoreAsync(_first, _third);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Number.ShouldBe(4);
        result.Value.Origin.ShouldBe(PlanVersionOrigin.Restore);
        result.Value.RestoredFromVersionNumber.ShouldBe(1);
        result.Value.BasedOnVersionNumber.ShouldBe(3);
        result.Value.IsCurrent.ShouldBeTrue();
        result.Value.CreatedAt.ShouldBe(_time.GetUtcNow());
        result.Value.Tasks.Single(task => task.TaskId == "T1").EstimatedHours.ShouldBe(20m);
        _saved.ShouldNotBeNull().RestoredFrom.ShouldBe(new RestoredFrom(_first.Version.Id, 1));
        _saved.BasedOnVersionId.ShouldBe(_third.Version.Id);
    }

    [Fact]
    public async Task The_restored_content_is_a_frozen_copy_and_nothing_is_allocated()
    {
        await RestoreAsync(_first, _third);

        PlanContent saved = _savedContent.ShouldNotBeNull();
        saved.Tasks.ShouldBe(_first.Content.Tasks);
        saved.Allocation.ShouldBe(_first.Content.Allocation);
        saved.Pins.ShouldBe(_first.Content.Pins);
        saved.Pool.ShouldBe(_first.Content.Pool);
        saved.Policy.ShouldBe(_first.Content.Policy);
        saved.Epics.ShouldBe(_first.Content.Epics);
        saved.Stories.ShouldBe(_first.Content.Stories);
        saved.RiskPolicy.ShouldBe(PlanRiskFinderBuilder.Policy);
        _allocator.DidNotReceive().Allocate(Arg.Any<AllocationRequest>());
    }

    [Fact]
    public async Task The_earlier_versions_stay_and_the_new_version_has_no_commentary_or_risk_review()
    {
        Result<PlanVersionResponse> result = await RestoreAsync(_first, _third);

        await _plans.Received(1).TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>());
        result.Value.Commentary.Explanations.ShouldBeEmpty();
    }

    [Fact]
    public async Task Restoring_the_latest_restored_version_again_works_from_version_four_to_five()
    {
        StoredPlanVersion fourth = new(_third.Version.CreateRestoredFrom(_first.Version, _time.GetUtcNow()), _first.Content);
        _plans.FindAsync(fourth.Version.ProjectId, fourth.Version.Id, Arg.Any<CancellationToken>()).Returns(fourth);
        _plans.NextNumberAsync(_first.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(5);

        Result<PlanVersionResponse> result = await RestoreAsync(_second, fourth);

        result.Value.Number.ShouldBe(5);
        result.Value.RestoredFromVersionNumber.ShouldBe(2);
        result.Value.Tasks.Single(task => task.TaskId == "T1").EstimatedHours.ShouldBe(30m);
    }

    [Fact]
    public async Task The_current_version_cannot_be_restored()
    {
        Result<PlanVersionResponse> result = await RestoreAsync(_third, _third);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.RestoreCurrentVersion(3));
        result.Errors[0].Message.ShouldBe("Version 3 is already the current version.");
        await _plans.DidNotReceive().TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_screen_that_is_not_on_the_latest_version_is_stale()
    {
        Result<PlanVersionResponse> result = await RestoreAsync(_first, _second);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionStale);
        await _plans.DidNotReceive().TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_running_run_refuses_the_edit_before_anything_is_allocated_or_saved()
    {
        _runs.HasRunningRunAsync(_first.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(true);

        Result<PlanVersionResponse> result = await RestoreAsync(_first, _third);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.RunInProgress);
        _allocator.DidNotReceive().Allocate(Arg.Any<AllocationRequest>());
        await _plans.DidNotReceive().TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Losing_the_race_for_the_next_number_is_stale()
    {
        _plans.TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>()).Returns(false);

        Result<PlanVersionResponse> result = await RestoreAsync(_first, _third);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionStale);
    }

    [Fact]
    public async Task A_missing_version_or_current_version_is_not_found()
    {
        var unknown = new Guid("11111111-1111-4111-8111-111111111111");
        Guid project = _first.Version.ProjectId.Value;

        Result<PlanVersionResponse> missingSource = await _handler.HandleAsync(
            new RestorePlanVersionCommand(project, unknown, _third.Version.Id.Value, PlanFilterRequest.None), TestContext.Current.CancellationToken);
        Result<PlanVersionResponse> missingCurrent = await _handler.HandleAsync(
            new RestorePlanVersionCommand(project, _first.Version.Id.Value, unknown, PlanFilterRequest.None), TestContext.Current.CancellationToken);

        missingSource.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionNotFound);
        missingCurrent.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionNotFound);
    }

    [Fact]
    public async Task A_project_that_does_not_exist_is_not_found()
    {
        Result<PlanVersionResponse> result = await _handler.HandleAsync(
            new RestorePlanVersionCommand(Guid.NewGuid(), _first.Version.Id.Value, _third.Version.Id.Value, PlanFilterRequest.None),
            TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ProjectErrors.ProjectNotFound);
    }

    [Fact]
    public async Task A_bad_filter_is_a_validation_error_before_anything_is_saved()
    {
        Result<PlanVersionResponse> result = await _handler.HandleAsync(
            new RestorePlanVersionCommand(
                _first.Version.ProjectId.Value, _first.Version.Id.Value, _third.Version.Id.Value, new PlanFilterRequest(null, null, null, "Nope")),
            TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        await _plans.DidNotReceive().TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_missing_current_version_id_is_a_validation_error()
    {
        Result<PlanVersionResponse> result = await _handler.HandleAsync(
            new RestorePlanVersionCommand(_first.Version.ProjectId.Value, _first.Version.Id.Value, Guid.Empty, PlanFilterRequest.None),
            TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.CurrentVersionRequired);
    }

    private static StoredPlanVersion Edit(StoredPlanVersion basedOn, EstimateChange change, decimal hours) =>
        new(
            basedOn.Version.CreateNext(change, ProjectBuilder.Now.AddHours(basedOn.Version.Number)),
            basedOn.Content with
            {
                Tasks = [.. basedOn.Content.Tasks.Select(task => task.TaskId == "T1" ? task with { EstimatedHours = hours } : task)],
            });

    private Task<Result<PlanVersionResponse>> RestoreAsync(StoredPlanVersion source, StoredPlanVersion current) => _handler.HandleAsync(
        new RestorePlanVersionCommand(source.Version.ProjectId.Value, source.Version.Id.Value, current.Version.Id.Value, PlanFilterRequest.None),
        TestContext.Current.CancellationToken);
}
