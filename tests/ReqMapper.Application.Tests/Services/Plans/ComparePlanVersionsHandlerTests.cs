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
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.Plans;

public sealed class ComparePlanVersionsHandlerTests
{
    private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
    private readonly IPlanVersionRepository _plans = Substitute.For<IPlanVersionRepository>();
    private readonly IPlanningRunRepository _runs = Substitute.For<IPlanningRunRepository>();
    private readonly ITeamMemberRepository _members = Substitute.For<ITeamMemberRepository>();
    private readonly StoredPlanVersion _first = PlanVersionBuilder.First();
    private readonly StoredPlanVersion _second;
    private readonly ComparePlanVersionsHandler _handler;

    public ComparePlanVersionsHandlerTests()
    {
        PlanContent content = _first.Content;
        _second = new StoredPlanVersion(
            _first.Version.CreateNext(new EstimateChange("T1", 20m, 30m), ProjectBuilder.Now.AddHours(1)),
            content with { Tasks = [.. content.Tasks.Select(task => task.TaskId == "T1" ? task with { EstimatedHours = 30m } : task)] });
        _projects.FindAsync(_first.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(ProjectBuilder.Valid());
        _members.ListAsync(Arg.Any<CancellationToken>()).Returns(new List<TeamMember>());
        Store(_first);
        Store(_second);
        PlanRiskFinder finder = PlanRiskFinderBuilder.Create();
        _handler = new ComparePlanVersionsHandler(
            new NextPlanVersionWriter(
                _projects,
                _plans,
                _runs,
                Substitute.For<ReqMapper.Agents.Abstractions.Allocation.IPlanAllocator>(),
                finder,
                new PlanVersionPresenter(_members, FakeSkillAliasGroups.Empty(), _plans, FakePlanningRunScopes.Empty(), finder),
                TimeProvider.System),
            finder,
            _members);
    }

    [Fact]
    public async Task Two_versions_are_compared_in_the_order_asked()
    {
        Result<PlanVersionComparisonResponse> result = await CompareAsync(_first, _second);

        PlanVersionComparisonResponse comparison = result.Value;
        comparison.FromVersionId.ShouldBe(_first.Version.Id.Value);
        comparison.FromNumber.ShouldBe(1);
        comparison.ToVersionId.ShouldBe(_second.Version.Id.Value);
        comparison.ToNumber.ShouldBe(2);
        TaskChangeResponse task = comparison.Tasks.ShouldHaveSingleItem();
        task.TaskId.ShouldBe("T1");
        task.FromEstimatedHours.ShouldBe(20m);
        task.ToEstimatedHours.ShouldBe(30m);
        comparison.RisksAdded.ShouldBeEmpty();
        comparison.RisksRemoved.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_member_who_is_no_longer_on_the_team_has_no_name()
    {
        Result<PlanVersionComparisonResponse> result = await CompareAsync(_first, _second);

        MemberHoursComparisonResponse member = result.Value.Members.ShouldHaveSingleItem();
        member.MemberId.ShouldBe(PlanVersionBuilder.MemberId);
        member.MemberName.ShouldBeNull();
        member.DifferenceHours.ShouldBe(0m);
    }

    [Fact]
    public async Task A_placeholder_added_by_a_what_if_is_named_by_its_label()
    {
        var placeholderId = new ReqMapper.Agents.Abstractions.Matching.MemberId(Domain.ResourcePool.MemberId.New().Value);
        PlanContent content = _second.Content;
        StoredPlanVersion withPlaceholder = _second with
        {
            Content = content with
            {
                Pool = content.Pool with
                {
                    Members = [.. content.Pool.Members, new ReqMapper.Agents.Abstractions.Matching.MemberAvailability(placeholderId, [], 30m, 0m)],
                },
                Allocation = content.Allocation with
                {
                    Loads = [.. content.Allocation.Loads, new ReqMapper.Agents.Abstractions.Planning.MemberLoad(placeholderId, 100m, 12m)],
                },
                Placeholders = [new PlanPlaceholder(placeholderId, "Senior Angular dev")],
            },
        };
        Store(withPlaceholder);

        Result<PlanVersionComparisonResponse> result = await CompareAsync(_first, withPlaceholder);

        result.Value.Members.Single(member => member.MemberId == placeholderId.Value).MemberName.ShouldBe("Senior Angular dev");
    }

    [Fact]
    public async Task A_version_cannot_be_compared_with_itself()
    {
        Result<PlanVersionComparisonResponse> result = await CompareAsync(_first, _first);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.CompareSameVersion);
    }

    [Fact]
    public async Task A_missing_version_is_not_found_on_either_side()
    {
        var unknown = new Guid("11111111-1111-4111-8111-111111111111");
        Guid project = _first.Version.ProjectId.Value;

        Result<PlanVersionComparisonResponse> missingFrom = await _handler.HandleAsync(
            new ComparePlanVersionsQuery(project, unknown, _second.Version.Id.Value), TestContext.Current.CancellationToken);
        Result<PlanVersionComparisonResponse> missingTo = await _handler.HandleAsync(
            new ComparePlanVersionsQuery(project, _first.Version.Id.Value, unknown), TestContext.Current.CancellationToken);

        missingFrom.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionNotFound);
        missingTo.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionNotFound);
    }

    [Fact]
    public async Task A_project_that_does_not_exist_is_not_found()
    {
        Result<PlanVersionComparisonResponse> result = await _handler.HandleAsync(
            new ComparePlanVersionsQuery(Guid.NewGuid(), _first.Version.Id.Value, _second.Version.Id.Value), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ProjectErrors.ProjectNotFound);
    }

    [Fact]
    public async Task A_missing_version_id_is_a_validation_error_on_that_side()
    {
        Guid project = _first.Version.ProjectId.Value;

        Result<PlanVersionComparisonResponse> noFrom = await _handler.HandleAsync(
            new ComparePlanVersionsQuery(project, Guid.Empty, _second.Version.Id.Value), TestContext.Current.CancellationToken);
        Result<PlanVersionComparisonResponse> noTo = await _handler.HandleAsync(
            new ComparePlanVersionsQuery(project, _first.Version.Id.Value, Guid.Empty), TestContext.Current.CancellationToken);

        noFrom.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.FromVersionRequired);
        noTo.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.ToVersionRequired);
    }

    private void Store(StoredPlanVersion stored) =>
        _plans.FindAsync(stored.Version.ProjectId, stored.Version.Id, Arg.Any<CancellationToken>()).Returns(stored);

    private Task<Result<PlanVersionComparisonResponse>> CompareAsync(StoredPlanVersion from, StoredPlanVersion to) => _handler.HandleAsync(
        new ComparePlanVersionsQuery(from.Version.ProjectId.Value, from.Version.Id.Value, to.Version.Id.Value), TestContext.Current.CancellationToken);
}
