using Microsoft.Extensions.Time.Testing;
using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Contracts.Repositories.Documents;
using PlanForge.Application.Contracts.Services.Documents;
using PlanForge.Application.Services.Documents;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Services.Documents;

public sealed class RecoverInterruptedDocumentHandlerTests
{
    private const int MaxAttempts = 3;

    private readonly IRequirementsDocumentRepository _documents = Substitute.For<IRequirementsDocumentRepository>();
    private readonly IDocumentChunkStore _chunks = Substitute.For<IDocumentChunkStore>();
    private readonly RecordingJobScheduler _scheduler;
    private readonly IIngestionProgressPublisher _publisher = Substitute.For<IIngestionProgressPublisher>();
    private readonly FakeTimeProvider _time = new(ProjectBuilder.Now);
    private readonly ProjectId _projectId = ProjectId.New();
    private readonly List<string> _events = [];

    public RecoverInterruptedDocumentHandlerTests()
    {
        _documents.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _events.Add("save");
            return Task.CompletedTask;
        });
        _publisher.When(publisher => publisher.Publish(Arg.Any<DocumentProgress>())).Do(_ => _events.Add("publish"));
        _scheduler = new RecordingJobScheduler(() => _events.Add("schedule"));
    }

    [Fact]
    public async Task An_interrupted_document_is_queued_again_with_its_chunks_forgotten()
    {
        RequirementsDocument document = Given(DocumentStatus.Extracting);

        Result result = await RecoverAsync(document, MaxAttempts);

        result.IsSuccess.ShouldBeTrue();
        document.Status.ShouldBe(DocumentStatus.Queued);
        await _chunks.Received(1).DeleteForDocumentAsync(document.Id, TestContext.Current.CancellationToken);
        await _documents.Received(1).SaveChangesAsync(TestContext.Current.CancellationToken);
        _publisher.Received(1).Publish(Arg.Is<DocumentProgress>(p => p.DocumentId == document.Id && p.Status == DocumentStatus.Queued));
        _scheduler.Jobs.ShouldHaveSingleItem().ShouldBe(new IngestionJob(document.Id, document.OwnerId));
    }

    [Fact]
    public async Task The_status_is_saved_before_it_is_published_and_the_job_scheduled()
    {
        RequirementsDocument document = Given(DocumentStatus.Chunking);

        await RecoverAsync(document, MaxAttempts);

        _events.ShouldBe(["save", "publish", "schedule"]);
    }

    [Fact]
    public async Task A_document_that_already_started_the_maximum_number_of_times_fails_and_is_not_scheduled()
    {
        RequirementsDocument document = Given(DocumentStatus.Extracting);

        Result result = await RecoverAsync(document, maxAttempts: 1);

        result.IsSuccess.ShouldBeTrue();
        document.Status.ShouldBe(DocumentStatus.Failed);
        document.Failure.ShouldNotBeNull().Code.ShouldBe("Documents.ProcessingInterrupted");
        _publisher.Received(1).Publish(Arg.Is<DocumentProgress>(p => p.Status == DocumentStatus.Failed && p.Failure != null));
        _scheduler.Jobs.ShouldBeEmpty();
        await _chunks.Received(1).DeleteForDocumentAsync(document.Id, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_finished_document_is_a_conflict_and_nothing_changes()
    {
        RequirementsDocument document = Given(DocumentStatus.Ready);

        Result result = await RecoverAsync(document, MaxAttempts);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.Conflict);
        document.Status.ShouldBe(DocumentStatus.Ready);
        await _chunks.DidNotReceiveWithAnyArgs().DeleteForDocumentAsync(default, TestContext.Current.CancellationToken);
        await _documents.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        _publisher.DidNotReceiveWithAnyArgs().Publish(default!);
    }

    [Fact]
    public async Task A_document_that_is_gone_is_not_found()
    {
        var handler = CreateHandler(MaxAttempts);

        Result result = await handler.HandleAsync(
            new RecoverInterruptedDocumentCommand(DocumentId.New()), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(DocumentErrors.DocumentNotFound);
        _publisher.DidNotReceiveWithAnyArgs().Publish(default!);
    }

    private RequirementsDocument Given(DocumentStatus status)
    {
        RequirementsDocument document = DocumentBuilder.In(_projectId, status);
        _documents.FindAsync(document.Id, Arg.Any<CancellationToken>()).Returns(document);
        return document;
    }

    private Task<Result> RecoverAsync(RequirementsDocument document, int maxAttempts) =>
        CreateHandler(maxAttempts).HandleAsync(
            new RecoverInterruptedDocumentCommand(document.Id), TestContext.Current.CancellationToken);

    private RecoverInterruptedDocumentHandler CreateHandler(int maxAttempts) =>
        new(_documents, _chunks, _scheduler, _publisher, new IngestionPolicy(1_000, 500, maxAttempts), _time);
}
