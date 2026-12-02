using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Application.Models.Planning;
using ReqMapper.Application.Services.Planning;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.Planning;

public sealed class GetLatestPlanningRunHandlerTests
{
    private readonly IPlanningRunRepository _runs = Substitute.For<IPlanningRunRepository>();
    private readonly ProjectId _projectId = ProjectId.New();

    [Fact]
    public async Task The_newest_run_of_the_project_is_returned()
    {
        PlanningRun run = PlanningRunBuilder.AwaitingReview(_projectId);
        _runs.FindLatestAsync(_projectId, Arg.Any<CancellationToken>()).Returns(run);

        Result<PlanningRunResponse> result = await Handler().HandleAsync(
            new GetLatestPlanningRunQuery(_projectId.Value), TestContext.Current.CancellationToken);

        result.Value.RunId.ShouldBe(run.Id.Value);
        result.Value.Status.ShouldBe(nameof(PlanningRunStatus.AwaitingBlueprintReview));
    }

    [Fact]
    public async Task A_project_without_runs_has_no_run_yet()
    {
        Result<PlanningRunResponse> result = await Handler().HandleAsync(
            new GetLatestPlanningRunQuery(_projectId.Value), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.NoRunYet);
    }

    [Fact]
    public async Task An_empty_project_id_has_no_run_yet()
    {
        Result<PlanningRunResponse> result = await Handler().HandleAsync(
            new GetLatestPlanningRunQuery(Guid.Empty), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.NoRunYet);
    }

    private GetLatestPlanningRunHandler Handler() => new(_runs, PlanningRunPresenterBuilder.Create(_runs));
}
