using System.Threading.Channels;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Application.Contracts.Models.Progress;
using ReqMapper.Application.Contracts.Repositories.Documents;
using ReqMapper.Application.Contracts.Services.Documents;
using ReqMapper.Application.Models.Documents;
using ReqMapper.Application.Services.Documents;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.Documents;

public sealed class WatchDocumentProgressHandlerTests
{
    private readonly IRequirementsDocumentRepository _documents = Substitute.For<IRequirementsDocumentRepository>();
    private readonly IIngestionProgressFeed _feed = Substitute.For<IIngestionProgressFeed>();
    private readonly Channel<DocumentProgress> _channel = Channel.CreateUnbounded<DocumentProgress>();
    private readonly ProjectId _projectId = ProjectId.New();
    private readonly WatchDocumentProgressHandler _handler;
    private int _released;

    public WatchDocumentProgressHandlerTests()
    {
        _feed.Subscribe(Arg.Any<DocumentId>()).Returns(_ => new ProgressSubscription<DocumentProgress>(
            _channel.Reader,
            () =>
            {
                _released++;
                return ValueTask.CompletedTask;
            }));
        _handler = new WatchDocumentProgressHandler(_documents, _feed);
    }

    [Fact]
    public async Task The_saved_state_comes_first_then_every_new_state_until_the_document_is_ready()
    {
        RequirementsDocument document = Given(DocumentStatus.Extracting);
        _channel.Writer.TryWrite(new DocumentProgress(document.Id, DocumentStatus.Extracting, 50, null, null));
        _channel.Writer.TryWrite(new DocumentProgress(document.Id, DocumentStatus.Chunking, null, null, null));
        _channel.Writer.TryWrite(new DocumentProgress(document.Id, DocumentStatus.Ready, null, 4, null));
        _channel.Writer.TryWrite(new DocumentProgress(document.Id, DocumentStatus.Ready, null, 4, null));

        List<DocumentProgress> seen = await WatchAsync(document);

        seen.Select(progress => progress.Status).ShouldBe(
            [DocumentStatus.Extracting, DocumentStatus.Extracting, DocumentStatus.Chunking, DocumentStatus.Ready]);
        seen[1].Percent.ShouldBe(50);
        seen[^1].ChunkCount.ShouldBe(4);
        _released.ShouldBe(1);
    }

    [Fact]
    public async Task A_state_published_before_the_saved_state_was_read_is_not_sent_again()
    {
        RequirementsDocument document = Given(DocumentStatus.Extracting);
        _channel.Writer.TryWrite(new DocumentProgress(document.Id, DocumentStatus.Checking, null, null, null));
        _channel.Writer.TryWrite(new DocumentProgress(document.Id, DocumentStatus.Extracting, 10, null, null));
        _channel.Writer.TryWrite(new DocumentProgress(document.Id, DocumentStatus.Ready, null, 2, null));

        List<DocumentProgress> seen = await WatchAsync(document);

        seen.Select(progress => progress.Status).ShouldBe(
            [DocumentStatus.Extracting, DocumentStatus.Extracting, DocumentStatus.Ready]);
    }

    [Theory]
    [InlineData(DocumentStatus.Ready)]
    [InlineData(DocumentStatus.Failed)]
    public async Task A_document_that_is_already_finished_gives_its_state_and_closes_at_once(DocumentStatus status)
    {
        RequirementsDocument document = Given(status);

        List<DocumentProgress> seen = await WatchAsync(document);

        seen.ShouldHaveSingleItem().Status.ShouldBe(status);
        _released.ShouldBe(1);
    }

    [Fact]
    public async Task A_failed_state_closes_the_stream_and_carries_the_reason()
    {
        RequirementsDocument document = Given(DocumentStatus.Checking);
        var failure = new DocumentFailure("Documents.NoText", "The document contains no text.");
        _channel.Writer.TryWrite(new DocumentProgress(document.Id, DocumentStatus.Failed, null, null, failure));

        List<DocumentProgress> seen = await WatchAsync(document);

        seen[^1].Failure.ShouldBe(failure);
        seen.Count.ShouldBe(2);
    }

    [Fact]
    public async Task An_unknown_document_is_not_found_and_the_subscription_is_released()
    {
        Result<IAsyncEnumerable<DocumentProgress>> result = await _handler.HandleAsync(
            new WatchDocumentProgressQuery(_projectId.Value, DocumentId.New().Value), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(DocumentErrors.DocumentNotFound);
        _released.ShouldBe(1);
    }

    [Fact]
    public async Task A_document_of_another_project_is_not_found_and_the_subscription_is_released()
    {
        RequirementsDocument document = Given(DocumentStatus.Queued);

        Result<IAsyncEnumerable<DocumentProgress>> result = await _handler.HandleAsync(
            new WatchDocumentProgressQuery(ProjectId.New().Value, document.Id.Value), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        _released.ShouldBe(1);
    }

    [Fact]
    public async Task An_empty_document_id_is_not_found_without_subscribing()
    {
        Result<IAsyncEnumerable<DocumentProgress>> result = await _handler.HandleAsync(
            new WatchDocumentProgressQuery(_projectId.Value, Guid.Empty), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.NotFound);
        _feed.DidNotReceiveWithAnyArgs().Subscribe(default);
    }

    [Fact]
    public async Task Stopping_the_enumeration_early_releases_the_subscription()
    {
        RequirementsDocument document = Given(DocumentStatus.Queued);

        Result<IAsyncEnumerable<DocumentProgress>> result = await _handler.HandleAsync(
            new WatchDocumentProgressQuery(_projectId.Value, document.Id.Value), TestContext.Current.CancellationToken);
        await foreach (DocumentProgress first in result.Value.WithCancellation(TestContext.Current.CancellationToken))
        {
            first.Status.ShouldBe(DocumentStatus.Queued);
            break;
        }

        _released.ShouldBe(1);
    }

    private RequirementsDocument Given(DocumentStatus status)
    {
        RequirementsDocument document = DocumentBuilder.In(_projectId, status);
        _documents.FindAsync(document.Id, Arg.Any<CancellationToken>()).Returns(document);
        return document;
    }

    private async Task<List<DocumentProgress>> WatchAsync(RequirementsDocument document)
    {
        Result<IAsyncEnumerable<DocumentProgress>> result = await _handler.HandleAsync(
            new WatchDocumentProgressQuery(document.ProjectId.Value, document.Id.Value), TestContext.Current.CancellationToken);

        List<DocumentProgress> seen = [];
        await foreach (DocumentProgress progress in result.Value.WithCancellation(TestContext.Current.CancellationToken))
        {
            seen.Add(progress);
        }

        return seen;
    }
}
