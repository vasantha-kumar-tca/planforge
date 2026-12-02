using Microsoft.Extensions.Time.Testing;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Application.Contracts.Repositories.Documents;
using ReqMapper.Application.Contracts.Services.Documents;
using ReqMapper.Application.Services.Documents;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.Documents;

public sealed class FailUnprocessedDocumentHandlerTests
{
    private readonly IRequirementsDocumentRepository _documents = Substitute.For<IRequirementsDocumentRepository>();
    private readonly IDocumentChunkStore _chunks = Substitute.For<IDocumentChunkStore>();
    private readonly IIngestionProgressPublisher _publisher = Substitute.For<IIngestionProgressPublisher>();
    private readonly FakeTimeProvider _time = new(ProjectBuilder.Now);
    private readonly ProjectId _projectId = ProjectId.New();
    private readonly List<string> _events = [];

    public FailUnprocessedDocumentHandlerTests()
    {
        _documents.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _events.Add("save");
            return Task.CompletedTask;
        });
        _publisher.When(publisher => publisher.Publish(Arg.Any<DocumentProgress>())).Do(_ => _events.Add("publish"));
    }

    [Theory]
    [InlineData(DocumentStatus.Queued)]
    [InlineData(DocumentStatus.Extracting)]
    [InlineData(DocumentStatus.Chunking)]
    public async Task An_unfinished_document_fails_with_the_processing_error_and_its_chunks_are_deleted(DocumentStatus status)
    {
        RequirementsDocument document = Given(status);

        Result result = await HandleAsync(document.Id);

        result.IsSuccess.ShouldBeTrue();
        document.Status.ShouldBe(DocumentStatus.Failed);
        document.Failure.ShouldBe(new DocumentFailure(DocumentErrors.ProcessingError.Code, DocumentErrors.ProcessingError.Message));
        await _chunks.Received(1).DeleteForDocumentAsync(document.Id, TestContext.Current.CancellationToken);
        _publisher.Received(1).Publish(Arg.Is<DocumentProgress>(p => p.DocumentId == document.Id && p.Status == DocumentStatus.Failed));
    }

    [Fact]
    public async Task The_failure_is_saved_before_it_is_published()
    {
        RequirementsDocument document = Given(DocumentStatus.Extracting);

        await HandleAsync(document.Id);

        _events.ShouldBe(["save", "publish"]);
    }

    [Theory]
    [InlineData(DocumentStatus.Ready)]
    [InlineData(DocumentStatus.Failed)]
    public async Task A_finished_document_is_left_alone(DocumentStatus status)
    {
        RequirementsDocument document = Given(status);

        Result result = await HandleAsync(document.Id);

        result.IsSuccess.ShouldBeTrue();
        document.Status.ShouldBe(status);
        await _documents.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        _publisher.DidNotReceiveWithAnyArgs().Publish(default!);
    }

    [Fact]
    public async Task A_document_that_is_gone_is_skipped()
    {
        Result result = await HandleAsync(DocumentId.New());

        result.IsSuccess.ShouldBeTrue();
        await _chunks.DidNotReceiveWithAnyArgs().DeleteForDocumentAsync(default, TestContext.Current.CancellationToken);
        _publisher.DidNotReceiveWithAnyArgs().Publish(default!);
    }

    private RequirementsDocument Given(DocumentStatus status)
    {
        RequirementsDocument document = DocumentBuilder.In(_projectId, status);
        _documents.FindAsync(document.Id, Arg.Any<CancellationToken>()).Returns(document);
        return document;
    }

    private Task<Result> HandleAsync(DocumentId id) =>
        new FailUnprocessedDocumentHandler(_documents, _chunks, _publisher, _time)
            .HandleAsync(new FailUnprocessedDocumentCommand(id), TestContext.Current.CancellationToken);
}
