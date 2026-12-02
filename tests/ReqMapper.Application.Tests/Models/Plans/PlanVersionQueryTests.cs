using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Contracts.Repositories.Plans;
using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Application.Services.Plans;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Models.Plans;

public sealed class PlanVersionQueryTests
{
    private readonly IPlanVersionRepository _plans = Substitute.For<IPlanVersionRepository>();
    private readonly PlanVersionPresenter _presenter = new(Substitute.For<ITeamMemberRepository>());
    private readonly StoredPlanVersion _stored = PlanVersionBuilder.First();

    [Fact]
    public async Task The_latest_version_is_returned()
    {
        _plans.FindLatestAsync(_stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(_stored);

        Result<PlanVersionResponse> result = await new GetLatestPlanVersionHandler(_plans, _presenter).HandleAsync(
            new GetLatestPlanVersionQuery(_stored.Version.ProjectId.Value), TestContext.Current.CancellationToken);

        result.Value.VersionId.ShouldBe(_stored.Version.Id.Value);
    }

    [Fact]
    public async Task A_project_without_a_plan_has_no_plan_yet()
    {
        Result<PlanVersionResponse> result = await new GetLatestPlanVersionHandler(_plans, _presenter).HandleAsync(
            new GetLatestPlanVersionQuery(ProjectId.New().Value), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.NoPlanYet);
    }

    [Fact]
    public async Task An_empty_project_id_has_no_plan_yet()
    {
        Result<PlanVersionResponse> result = await new GetLatestPlanVersionHandler(_plans, _presenter).HandleAsync(
            new GetLatestPlanVersionQuery(Guid.Empty), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.NoPlanYet);
    }

    [Fact]
    public async Task A_version_is_returned_by_its_id()
    {
        _plans.FindAsync(_stored.Version.ProjectId, _stored.Version.Id, Arg.Any<CancellationToken>()).Returns(_stored);

        Result<PlanVersionResponse> result = await new GetPlanVersionHandler(_plans, _presenter).HandleAsync(
            new GetPlanVersionQuery(_stored.Version.ProjectId.Value, _stored.Version.Id.Value), TestContext.Current.CancellationToken);

        result.Value.Number.ShouldBe(1);
    }

    [Fact]
    public async Task An_unknown_version_is_not_found()
    {
        Result<PlanVersionResponse> result = await new GetPlanVersionHandler(_plans, _presenter).HandleAsync(
            new GetPlanVersionQuery(Guid.NewGuid(), Guid.NewGuid()), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionNotFound);
    }

    [Fact]
    public async Task An_empty_version_id_is_not_found()
    {
        Result<PlanVersionResponse> result = await new GetPlanVersionHandler(_plans, _presenter).HandleAsync(
            new GetPlanVersionQuery(_stored.Version.ProjectId.Value, Guid.Empty), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionNotFound);
    }
}
