using PlanForge.Application.Contracts.Repositories.Documents;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Contracts.Repositories.Projects;
using PlanForge.Application.Contracts.Services.Documents;
using PlanForge.Application.Models.Projects;
using PlanForge.Application.Services.Projects;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Services.Projects;

public sealed class DeleteProjectHandlerTests
{
    private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
    private readonly IRequirementsDocumentRepository _documents = Substitute.For<IRequirementsDocumentRepository>();
    private readonly IPlanningRunRepository _planningRuns = Substitute.For<IPlanningRunRepository>();
    private readonly IIngestionCancellation _cancellation = Substitute.For<IIngestionCancellation>();
    private readonly IDocumentFileStore _fileStore = Substitute.For<IDocumentFileStore>();
    private readonly IIngestionProgressPublisher _publisher = Substitute.For<IIngestionProgressPublisher>();
    private readonly DeleteProjectHandler _handler;

    public DeleteProjectHandlerTests() =>
        _handler = new DeleteProjectHandler(_projects, _documents, _planningRuns, _cancellation, _fileStore, _publisher);

    [Fact]
    public async Task Deleting_a_project_removes_it_saves_and_deletes_every_document_file()
    {
        Project project = ProjectBuilder.Valid();
        RequirementsDocument ready = DocumentBuilder.In(project.Id, DocumentStatus.Ready);
        RequirementsDocument failed = DocumentBuilder.In(project.Id, DocumentStatus.Failed);
        GivenProject(project, ready, failed);

        Result result = await _handler.HandleAsync(
            new DeleteProjectCommand(project.Id.Value), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        _projects.Received(1).Remove(project);
        await _projects.Received(1).SaveChangesAsync(TestContext.Current.CancellationToken);
        await _fileStore.Received(1).DeleteAsync(ready.Id, TestContext.Current.CancellationToken);
        await _fileStore.Received(1).DeleteAsync(failed.Id, TestContext.Current.CancellationToken);
        _publisher.Received(1).Close(ready.Id);
        _publisher.Received(1).Close(failed.Id);
    }

    [Theory]
    [InlineData(DocumentStatus.Queued)]
    [InlineData(DocumentStatus.Checking)]
    [InlineData(DocumentStatus.Extracting)]
    [InlineData(DocumentStatus.Chunking)]
    public async Task A_document_that_is_still_processing_is_stopped_before_the_rows_are_deleted(DocumentStatus status)
    {
        Project project = ProjectBuilder.Valid();
        RequirementsDocument running = DocumentBuilder.In(project.Id, status);
        GivenProject(project, running);

        await _handler.HandleAsync(new DeleteProjectCommand(project.Id.Value), TestContext.Current.CancellationToken);

        Received.InOrder(() =>
        {
            _cancellation.StopProcessingAsync(running.Id, Arg.Any<CancellationToken>());
            _projects.Remove(project);
            _projects.SaveChangesAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Only_documents_that_are_not_finished_are_stopped()
    {
        Project project = ProjectBuilder.Valid();
        RequirementsDocument running = DocumentBuilder.In(project.Id, DocumentStatus.Extracting);
        RequirementsDocument ready = DocumentBuilder.In(project.Id, DocumentStatus.Ready);
        RequirementsDocument failed = DocumentBuilder.In(project.Id, DocumentStatus.Failed);
        GivenProject(project, running, ready, failed);

        await _handler.HandleAsync(new DeleteProjectCommand(project.Id.Value), TestContext.Current.CancellationToken);

        await _cancellation.Received(1).StopProcessingAsync(running.Id, Arg.Any<CancellationToken>());
        await _cancellation.DidNotReceive().StopProcessingAsync(ready.Id, Arg.Any<CancellationToken>());
        await _cancellation.DidNotReceive().StopProcessingAsync(failed.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Files_are_deleted_only_after_the_rows_are_saved()
    {
        Project project = ProjectBuilder.Valid();
        RequirementsDocument document = DocumentBuilder.In(project.Id, DocumentStatus.Ready);
        GivenProject(project, document);

        await _handler.HandleAsync(new DeleteProjectCommand(project.Id.Value), TestContext.Current.CancellationToken);

        Received.InOrder(() =>
        {
            _projects.SaveChangesAsync(Arg.Any<CancellationToken>());
            _fileStore.DeleteAsync(document.Id, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task A_project_without_documents_is_deleted_without_stopping_or_deleting_files()
    {
        Project project = ProjectBuilder.Valid();
        GivenProject(project);

        Result result = await _handler.HandleAsync(
            new DeleteProjectCommand(project.Id.Value), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        _projects.Received(1).Remove(project);
        await _cancellation.DidNotReceiveWithAnyArgs().StopProcessingAsync(default, TestContext.Current.CancellationToken);
        await _fileStore.DidNotReceiveWithAnyArgs().DeleteAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_project_with_a_running_planning_run_is_not_deleted()
    {
        Project project = ProjectBuilder.Valid();
        GivenProject(project);
        _planningRuns.HasRunningRunAsync(project.Id, Arg.Any<CancellationToken>()).Returns(true);

        Result result = await _handler.HandleAsync(
            new DeleteProjectCommand(project.Id.Value), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.ProjectHasActiveRun);
        _projects.DidNotReceiveWithAnyArgs().Remove(default!);
        await _fileStore.DidNotReceiveWithAnyArgs().DeleteAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Deleting_an_unknown_project_returns_not_found_and_touches_nothing()
    {
        Result result = await _handler.HandleAsync(
            new DeleteProjectCommand(ProjectId.New().Value), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ProjectErrors.ProjectNotFound);
        _projects.DidNotReceiveWithAnyArgs().Remove(default!);
        await _cancellation.DidNotReceiveWithAnyArgs().StopProcessingAsync(default, TestContext.Current.CancellationToken);
        await _fileStore.DidNotReceiveWithAnyArgs().DeleteAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Deleting_a_project_with_an_empty_id_returns_not_found()
    {
        Result result = await _handler.HandleAsync(
            new DeleteProjectCommand(Guid.Empty), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.NotFound);
    }

    private void GivenProject(Project project, params RequirementsDocument[] documents)
    {
        _projects.FindAsync(project.Id, Arg.Any<CancellationToken>()).Returns(project);
        _documents.ListForProjectAsync(project.Id, Arg.Any<CancellationToken>()).Returns(documents);
    }
}
