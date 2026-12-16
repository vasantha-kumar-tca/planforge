using PlanForge.Application.Contracts.Repositories.Documents;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Contracts.Services.Documents;
using PlanForge.Application.Models.Documents;
using PlanForge.Application.Services.Documents;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Services.Documents;

public sealed class DeleteRequirementsDocumentHandlerTests
{
    private readonly IRequirementsDocumentRepository _documents = Substitute.For<IRequirementsDocumentRepository>();
    private readonly IPlanningRunRepository _planningRuns = Substitute.For<IPlanningRunRepository>();
    private readonly IIngestionCancellation _cancellation = Substitute.For<IIngestionCancellation>();
    private readonly IDocumentFileStore _fileStore = Substitute.For<IDocumentFileStore>();
    private readonly IIngestionProgressPublisher _publisher = Substitute.For<IIngestionProgressPublisher>();
    private readonly ProjectId _projectId = ProjectId.New();
    private readonly DeleteRequirementsDocumentHandler _handler;

    public DeleteRequirementsDocumentHandlerTests() =>
        _handler = new DeleteRequirementsDocumentHandler(_documents, _planningRuns, _cancellation, _fileStore, _publisher);

    [Theory]
    [InlineData(DocumentStatus.Ready)]
    [InlineData(DocumentStatus.Failed)]
    public async Task A_finished_document_is_removed_saved_and_its_file_deleted_without_stopping_anything(DocumentStatus status)
    {
        RequirementsDocument document = Given(status);

        Result result = await DeleteAsync(document);

        result.IsSuccess.ShouldBeTrue();
        _documents.Received(1).Remove(document);
        await _documents.Received(1).SaveChangesAsync(TestContext.Current.CancellationToken);
        await _fileStore.Received(1).DeleteAsync(document.Id, TestContext.Current.CancellationToken);
        _publisher.Received(1).Close(document.Id);
        await _cancellation.DidNotReceiveWithAnyArgs().StopProcessingAsync(default, TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData(DocumentStatus.Queued)]
    [InlineData(DocumentStatus.Checking)]
    [InlineData(DocumentStatus.Extracting)]
    [InlineData(DocumentStatus.Chunking)]
    public async Task A_document_that_is_still_processing_is_stopped_before_it_is_removed(DocumentStatus status)
    {
        RequirementsDocument document = Given(status);

        Result result = await DeleteAsync(document);

        result.IsSuccess.ShouldBeTrue();
        Received.InOrder(() =>
        {
            _cancellation.StopProcessingAsync(document.Id, Arg.Any<CancellationToken>());
            _documents.Remove(document);
            _documents.SaveChangesAsync(Arg.Any<CancellationToken>());
            _fileStore.DeleteAsync(document.Id, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task A_document_is_not_deleted_while_its_project_has_a_running_planning_run()
    {
        RequirementsDocument document = Given(DocumentStatus.Ready);
        _planningRuns.HasRunningRunAsync(_projectId, Arg.Any<CancellationToken>()).Returns(true);

        Result result = await DeleteAsync(document);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.DocumentInActiveRun);
        _documents.DidNotReceiveWithAnyArgs().Remove(default!);
        await _fileStore.DidNotReceiveWithAnyArgs().DeleteAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task An_unknown_document_is_not_found_and_nothing_is_touched()
    {
        Result result = await _handler.HandleAsync(
            new DeleteRequirementsDocumentCommand(_projectId.Value, DocumentId.New().Value),
            TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(DocumentErrors.DocumentNotFound);
        _documents.DidNotReceiveWithAnyArgs().Remove(default!);
        await _fileStore.DidNotReceiveWithAnyArgs().DeleteAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_document_of_another_project_is_not_found()
    {
        RequirementsDocument document = Given(DocumentStatus.Ready);

        Result result = await _handler.HandleAsync(
            new DeleteRequirementsDocumentCommand(ProjectId.New().Value, document.Id.Value),
            TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(DocumentErrors.DocumentNotFound);
        _documents.DidNotReceiveWithAnyArgs().Remove(default!);
    }

    [Fact]
    public async Task Empty_ids_are_not_found()
    {
        Result result = await _handler.HandleAsync(
            new DeleteRequirementsDocumentCommand(Guid.Empty, Guid.Empty), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.NotFound);
    }

    [Fact]
    public async Task The_file_is_kept_when_saving_fails()
    {
        RequirementsDocument document = Given(DocumentStatus.Ready);
        _documents.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException(new InvalidOperationException("db down")));

        await Should.ThrowAsync<InvalidOperationException>(() => DeleteAsync(document));

        await _fileStore.DidNotReceiveWithAnyArgs().DeleteAsync(default, TestContext.Current.CancellationToken);
        _publisher.DidNotReceiveWithAnyArgs().Close(default);
    }

    private RequirementsDocument Given(DocumentStatus status)
    {
        RequirementsDocument document = DocumentBuilder.In(_projectId, status);
        _documents.FindAsync(document.Id, Arg.Any<CancellationToken>()).Returns(document);
        return document;
    }

    private Task<Result> DeleteAsync(RequirementsDocument document) =>
        _handler.HandleAsync(
            new DeleteRequirementsDocumentCommand(document.ProjectId.Value, document.Id.Value),
            TestContext.Current.CancellationToken);
}
