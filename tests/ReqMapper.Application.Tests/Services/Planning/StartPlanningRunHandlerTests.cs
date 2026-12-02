using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Repositories.Documents;
using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Application.Contracts.Repositories.Projects;
using ReqMapper.Application.Models.Planning;
using ReqMapper.Application.Services.Planning;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.Planning;

public sealed class StartPlanningRunHandlerTests
{
    private const int Parallelism = 4;

    private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
    private readonly IRequirementsDocumentRepository _documents = Substitute.For<IRequirementsDocumentRepository>();
    private readonly IPlanningRunRepository _runs = Substitute.For<IPlanningRunRepository>();
    private readonly RecordingPlanningJobScheduler _scheduler = new();
    private readonly IPlanningWorkflow _workflow = Substitute.For<IPlanningWorkflow>();
    private readonly RecordingPlanningProgressPublisher _published = new();
    private readonly Project _project = ProjectBuilder.Valid();
    private readonly StartPlanningRunHandler _handler;

    public StartPlanningRunHandlerTests()
    {
        _workflow.TopologyVersion.Returns(PlanningRunBuilder.TopologyVersion);
        _projects.FindAsync(_project.Id, Arg.Any<CancellationToken>()).Returns(_project);
        _runs.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(true);
        _handler = new StartPlanningRunHandler(
            _projects, _documents, _runs, _scheduler, _workflow, PlanningRunPresenterBuilder.Create(_runs, _published), new PlanningRunSettings(Parallelism, 3), TimeProvider.System);
    }

    [Fact]
    public async Task A_run_snapshots_only_the_ready_documents_and_queues_a_start_job()
    {
        RequirementsDocument ready = DocumentBuilder.In(_project.Id, DocumentStatus.Ready);
        RequirementsDocument chunking = DocumentBuilder.In(_project.Id, DocumentStatus.Chunking);
        RequirementsDocument failed = DocumentBuilder.In(_project.Id, DocumentStatus.Failed);
        GivenDocuments(ready, chunking, failed);
        PlanningRun? added = null;
        _runs.When(runs => runs.Add(Arg.Any<PlanningRun>())).Do(call => added = call.Arg<PlanningRun>());

        Result<StartPlanningRunResponse> result = await StartAsync();

        result.IsSuccess.ShouldBeTrue();
        added.ShouldNotBeNull();
        added.DocumentIds.ShouldBe([ready.Id]);
        added.MapParallelism.ShouldBe(Parallelism);
        added.TopologyVersion.ShouldBe(PlanningRunBuilder.TopologyVersion);
        result.Value.RunId.ShouldBe(added.Id.Value);
        _scheduler.Jobs.ShouldBe([new PlanningJob(added.Id, added.OwnerId, PlanningJobKind.Start)]);
    }

    [Fact]
    public async Task The_new_run_is_published_to_the_watchers_as_running()
    {
        GivenDocuments(DocumentBuilder.In(_project.Id, DocumentStatus.Ready));

        await StartAsync();

        PlanningRunResponse published = _published.Published.ShouldHaveSingleItem();
        published.Status.ShouldBe(nameof(PlanningRunStatus.Running));
        published.ProjectId.ShouldBe(_project.Id.Value);
    }

    [Fact]
    public async Task The_run_is_saved_before_its_job_is_queued()
    {
        GivenDocuments(DocumentBuilder.In(_project.Id, DocumentStatus.Ready));
        int savesWhenScheduled = -1;
        int saves = 0;
        _runs.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            saves++;
            return Task.FromResult(true);
        });
        _scheduler.OnScheduled = () => savesWhenScheduled = saves;

        await StartAsync();

        savesWhenScheduled.ShouldBe(1);
    }

    [Fact]
    public async Task A_start_that_loses_the_race_for_the_running_slot_is_a_conflict_and_queues_nothing()
    {
        GivenDocuments(DocumentBuilder.In(_project.Id, DocumentStatus.Ready));
        _runs.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(false);

        Result<StartPlanningRunResponse> result = await StartAsync();

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunAlreadyActive);
        _scheduler.Jobs.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_project_without_ready_documents_is_unprocessable_and_nothing_is_saved_or_queued()
    {
        GivenDocuments(DocumentBuilder.In(_project.Id, DocumentStatus.Extracting));

        Result<StartPlanningRunResponse> result = await StartAsync();

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.NoReadyDocuments);
        _runs.DidNotReceiveWithAnyArgs().Add(default!);
        _scheduler.Jobs.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_project_that_already_has_a_running_run_is_a_conflict()
    {
        GivenDocuments(DocumentBuilder.In(_project.Id, DocumentStatus.Ready));
        _runs.HasRunningRunAsync(_project.Id, Arg.Any<CancellationToken>()).Returns(true);

        Result<StartPlanningRunResponse> result = await StartAsync();

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunAlreadyActive);
        _runs.DidNotReceiveWithAnyArgs().Add(default!);
        _scheduler.Jobs.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_unknown_project_is_not_found()
    {
        Result<StartPlanningRunResponse> result = await _handler.HandleAsync(
            new StartPlanningRunCommand(ProjectId.New().Value), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ProjectErrors.ProjectNotFound);
        _runs.DidNotReceiveWithAnyArgs().Add(default!);
    }

    private void GivenDocuments(params RequirementsDocument[] documents) =>
        _documents.ListForProjectAsync(_project.Id, Arg.Any<CancellationToken>()).Returns(documents);

    private Task<Result<StartPlanningRunResponse>> StartAsync() =>
        _handler.HandleAsync(new StartPlanningRunCommand(_project.Id.Value), TestContext.Current.CancellationToken);
}
