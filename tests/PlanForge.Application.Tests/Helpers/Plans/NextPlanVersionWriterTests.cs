using Microsoft.Extensions.Time.Testing;
using PlanForge.Agents.Abstractions.Allocation;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Contracts.Repositories.Plans;
using PlanForge.Application.Contracts.Repositories.Projects;
using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Application.Helpers.Plans;
using PlanForge.Application.Models.Plans;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Helpers.Plans;

public sealed class NextPlanVersionWriterTests
{
    private readonly IPlanVersionRepository _plans = Substitute.For<IPlanVersionRepository>();
    private readonly IPlanningRunRepository _runs = Substitute.For<IPlanningRunRepository>();
    private readonly IPlanAllocator _allocator = Substitute.For<IPlanAllocator>();
    private readonly StoredPlanVersion _stored = PlanVersionBuilder.First();
    private readonly NextPlanVersionWriter _writer;

    public NextPlanVersionWriterTests()
    {
        _plans.NextNumberAsync(_stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(2);
        _plans.TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>()).Returns(true);
        _allocator.Allocate(Arg.Any<AllocationRequest>()).Returns(_stored.Content.Allocation);
        PlanRiskFinder finder = PlanRiskFinderBuilder.Create();
        _writer = new NextPlanVersionWriter(
            Substitute.For<IProjectRepository>(),
            _plans,
            _runs,
            _allocator,
            finder,
            new PlanVersionPresenter(Substitute.For<ITeamMemberRepository>(), FakeSkillAliasGroups.Empty(), _plans, FakePlanningRunScopes.Empty(), finder),
            new FakeTimeProvider(ProjectBuilder.Now.AddDays(1)));
    }

    [Fact]
    public async Task Save_is_refused_while_the_project_has_a_running_run()
    {
        _runs.HasRunningRunAsync(_stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(true);

        Result<PlanVersionResponse> result = await SaveAsync();

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.RunInProgress);
        _allocator.DidNotReceive().Allocate(Arg.Any<AllocationRequest>());
        await _plans.DidNotReceive().TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SaveContent_is_refused_while_the_project_has_a_running_run()
    {
        _runs.HasRunningRunAsync(_stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(true);

        Result<PlanVersionResponse> result = await SaveContentAsync();

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.RunInProgress);
        await _plans.DidNotReceive().TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_running_run_is_reported_before_a_stale_version()
    {
        _runs.HasRunningRunAsync(_stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(true);
        _plans.NextNumberAsync(_stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(5);

        Result<PlanVersionResponse> result = await SaveAsync();

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.RunInProgress);
    }

    [Fact]
    public async Task Without_a_running_run_the_edit_is_saved_as_the_next_version()
    {
        Result<PlanVersionResponse> result = await SaveAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.Number.ShouldBe(2);
    }

    [Fact]
    public async Task Only_this_projects_runs_are_asked_about()
    {
        _runs.HasRunningRunAsync(Arg.Is<ProjectId>(id => id != _stored.Version.ProjectId), Arg.Any<CancellationToken>()).Returns(true);

        Result<PlanVersionResponse> result = await SaveContentAsync();

        result.IsSuccess.ShouldBeTrue();
        await _runs.Received(1).HasRunningRunAsync(_stored.Version.ProjectId, Arg.Any<CancellationToken>());
    }

    private Task<Result<PlanVersionResponse>> SaveAsync() => _writer.SaveAsync(
        _stored,
        _stored.Content.Tasks,
        _stored.Content.Pins,
        (version, now) => version.CreateNext(new EstimateChange("T1", 20m, 30m), now),
        PlanBreakdownFilter.None,
        TestContext.Current.CancellationToken);

    private Task<Result<PlanVersionResponse>> SaveContentAsync() => _writer.SaveContentAsync(
        _stored,
        _stored.Content,
        (version, now) => version.CreateNext(new EstimateChange("T1", 20m, 30m), now),
        PlanBreakdownFilter.None,
        TestContext.Current.CancellationToken);
}
