using ReqMapper.Application.Contracts.Repositories.Documents;
using ReqMapper.Application.Models.Documents;
using ReqMapper.Application.Services.Documents;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.Documents;

public sealed class GetRequirementsDocumentHandlerTests
{
    private readonly IRequirementsDocumentRepository _documents = Substitute.For<IRequirementsDocumentRepository>();
    private readonly ProjectId _projectId = ProjectId.New();
    private readonly GetRequirementsDocumentHandler _handler;

    public GetRequirementsDocumentHandlerTests() => _handler = new GetRequirementsDocumentHandler(_documents);

    [Fact]
    public async Task A_document_of_the_project_is_returned_as_a_response()
    {
        RequirementsDocument document = DocumentBuilder.In(_projectId, DocumentStatus.Ready, "spec.md");
        _documents.FindAsync(document.Id, Arg.Any<CancellationToken>()).Returns(document);

        Result<DocumentResponse> result = await _handler.HandleAsync(
            new GetRequirementsDocumentQuery(_projectId.Value, document.Id.Value), TestContext.Current.CancellationToken);

        result.Value.Id.ShouldBe(document.Id.Value);
        result.Value.Status.ShouldBe("Ready");
        result.Value.FileName.ShouldBe("spec.md");
        result.Value.ChunkCount.ShouldBe(3);
    }

    [Fact]
    public async Task A_failed_document_returns_its_failure_reason()
    {
        RequirementsDocument document = DocumentBuilder.In(_projectId, DocumentStatus.Failed);
        _documents.FindAsync(document.Id, Arg.Any<CancellationToken>()).Returns(document);

        Result<DocumentResponse> result = await _handler.HandleAsync(
            new GetRequirementsDocumentQuery(_projectId.Value, document.Id.Value), TestContext.Current.CancellationToken);

        result.Value.Failure.ShouldNotBeNull().Code.ShouldBe(DocumentErrors.ProcessingError.Code);
    }

    [Fact]
    public async Task An_unknown_document_is_not_found()
    {
        Result<DocumentResponse> result = await _handler.HandleAsync(
            new GetRequirementsDocumentQuery(_projectId.Value, DocumentId.New().Value), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(DocumentErrors.DocumentNotFound);
    }

    [Fact]
    public async Task A_document_of_another_project_is_not_found()
    {
        RequirementsDocument document = DocumentBuilder.In(_projectId, DocumentStatus.Ready);
        _documents.FindAsync(document.Id, Arg.Any<CancellationToken>()).Returns(document);

        Result<DocumentResponse> result = await _handler.HandleAsync(
            new GetRequirementsDocumentQuery(ProjectId.New().Value, document.Id.Value), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(DocumentErrors.DocumentNotFound);
    }
}
