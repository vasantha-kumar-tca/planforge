using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Application.Models.Planning;
using ReqMapper.Application.Services.Planning;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.Planning;

public sealed class GetPlanningRunHandlerTests
{
    private readonly IPlanningRunRepository _runs = Substitute.For<IPlanningRunRepository>();
    private readonly ProjectId _projectId = ProjectId.New();

    [Fact]
    public async Task A_running_run_is_returned_with_its_progress_and_no_failure()
    {
        PlanningRun run = Given(PlanningRunBuilder.Running(_projectId));
        run.RecordProgress(PlanningRunStage.Analysing, 1, 4, ProjectBuilder.Now);

        Result<PlanningRunResponse> result = await new GetPlanningRunHandler(_runs, PlanningRunPresenterBuilder.Create(_runs)).HandleAsync(
            new GetPlanningRunQuery(_projectId.Value, run.Id.Value), TestContext.Current.CancellationToken);

        PlanningRunResponse response = result.Value;
        response.RunId.ShouldBe(run.Id.Value);
        response.Status.ShouldBe(nameof(PlanningRunStatus.Running));
        response.Stage.ShouldBe(nameof(PlanningRunStage.Analysing));
        response.ChunksAnalysed.ShouldBe(1);
        response.ChunkTotal.ShouldBe(4);
        response.Failure.ShouldBeNull();
    }

    [Fact]
    public async Task A_failed_run_reports_its_failure()
    {
        PlanningRun run = Given(PlanningRunBuilder.Running(_projectId));
        run.Fail("Unexpected", "Planning stopped.", ProjectBuilder.Now);

        Result<PlanningRunResponse> result = await new GetPlanningRunHandler(_runs, PlanningRunPresenterBuilder.Create(_runs)).HandleAsync(
            new GetPlanningRunQuery(_projectId.Value, run.Id.Value), TestContext.Current.CancellationToken);

        result.Value.Failure.ShouldBe(new PlanningFailureResponse("Unexpected", "Planning stopped."));
    }

    [Fact]
    public async Task A_run_of_another_project_is_not_found()
    {
        PlanningRun run = Given(PlanningRunBuilder.Running(_projectId));

        Result<PlanningRunResponse> result = await new GetPlanningRunHandler(_runs, PlanningRunPresenterBuilder.Create(_runs)).HandleAsync(
            new GetPlanningRunQuery(ProjectId.New().Value, run.Id.Value), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotFound);
    }

    [Fact]
    public async Task Empty_ids_are_not_found()
    {
        Result<PlanningRunResponse> result = await new GetPlanningRunHandler(_runs, PlanningRunPresenterBuilder.Create(_runs)).HandleAsync(
            new GetPlanningRunQuery(Guid.Empty, Guid.Empty), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.NotFound);
    }

    [Fact]
    public async Task The_evidence_of_a_run_is_mapped_with_its_source_locations()
    {
        PlanningRun run = Given(PlanningRunBuilder.Approved(_projectId));
        _runs.FindDigestAsync(run.Id, Arg.Any<CancellationToken>()).Returns(PlanningUpdates.Digest);

        Result<RequirementsDigestResponse> result = await new GetPlanningRunEvidenceHandler(_runs).HandleAsync(
            new GetPlanningRunEvidenceQuery(_projectId.Value, run.Id.Value), TestContext.Current.CancellationToken);

        RequirementsDigestResponse digest = result.Value;
        digest.ChunksAnalysed.ShouldBe(PlanningUpdates.Digest.ChunksAnalysed);
        digest.Capabilities.ShouldHaveSingleItem().EvidenceIds.ShouldBe([1]);
        digest.Technologies.ShouldHaveSingleItem().Stance.ShouldBe("Mandated");
        EvidenceResponse evidence = digest.Evidence.ShouldHaveSingleItem();
        evidence.Quote.ShouldBe("Use PostgreSQL.");
        evidence.DocumentName.ShouldBe("spec.md");
        evidence.StartLine.ShouldBe(3);
    }

    [Fact]
    public async Task The_evidence_of_a_run_that_has_not_analysed_yet_is_a_conflict()
    {
        PlanningRun run = Given(PlanningRunBuilder.Running(_projectId));

        Result<RequirementsDigestResponse> result = await new GetPlanningRunEvidenceHandler(_runs).HandleAsync(
            new GetPlanningRunEvidenceQuery(_projectId.Value, run.Id.Value), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.NoEvidenceYet);
    }

    [Fact]
    public async Task The_evidence_of_an_unknown_run_is_not_found()
    {
        Result<RequirementsDigestResponse> result = await new GetPlanningRunEvidenceHandler(_runs).HandleAsync(
            new GetPlanningRunEvidenceQuery(_projectId.Value, Guid.NewGuid()), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotFound);
    }

    private PlanningRun Given(PlanningRun run)
    {
        _runs.FindAsync(run.Id, Arg.Any<CancellationToken>()).Returns(run);
        return run;
    }
}
