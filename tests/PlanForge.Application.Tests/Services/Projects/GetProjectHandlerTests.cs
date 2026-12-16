using PlanForge.Application.Contracts.Repositories.Documents;
using PlanForge.Application.Contracts.Repositories.Projects;
using PlanForge.Application.Models.Documents;
using PlanForge.Application.Models.Projects;
using PlanForge.Application.Services.Projects;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Services.Projects;

public sealed class GetProjectHandlerTests
{
    private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
    private readonly IRequirementsDocumentRepository _documents = Substitute.For<IRequirementsDocumentRepository>();
    private readonly GetProjectHandler _handler;

    public GetProjectHandlerTests() => _handler = new GetProjectHandler(_projects, _documents);

    [Fact]
    public async Task The_project_is_returned_with_its_documents_oldest_first()
    {
        Project project = ProjectBuilder.Valid();
        RequirementsDocument newest = DocumentBuilder.In(
            project.Id, DocumentStatus.Ready, "new.md", ProjectBuilder.Now.AddHours(2));
        RequirementsDocument oldest = DocumentBuilder.In(
            project.Id, DocumentStatus.Queued, "old.md", ProjectBuilder.Now);
        RequirementsDocument middle = DocumentBuilder.In(
            project.Id, DocumentStatus.Failed, "mid.md", ProjectBuilder.Now.AddHours(1));
        _projects.FindAsync(project.Id, Arg.Any<CancellationToken>()).Returns(project);
        _documents.ListForProjectAsync(project.Id, Arg.Any<CancellationToken>()).Returns([newest, oldest, middle]);

        Result<ProjectDetailResponse> result = await _handler.HandleAsync(
            new GetProjectQuery(project.Id.Value), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Name.ShouldBe(project.Name);
        result.Value.DurationWeeks.ShouldBe(project.DurationWeeks);
        result.Value.Documents.Select(document => document.FileName).ShouldBe(["old.md", "mid.md", "new.md"]);
    }

    [Fact]
    public async Task A_document_is_mapped_with_its_status_and_failure()
    {
        Project project = ProjectBuilder.Valid();
        RequirementsDocument failed = DocumentBuilder.In(project.Id, DocumentStatus.Failed);
        _projects.FindAsync(project.Id, Arg.Any<CancellationToken>()).Returns(project);
        _documents.ListForProjectAsync(project.Id, Arg.Any<CancellationToken>()).Returns([failed]);

        Result<ProjectDetailResponse> result = await _handler.HandleAsync(
            new GetProjectQuery(project.Id.Value), TestContext.Current.CancellationToken);

        DocumentResponse document = result.Value.Documents.ShouldHaveSingleItem();
        document.Id.ShouldBe(failed.Id.Value);
        document.ProjectId.ShouldBe(project.Id.Value);
        document.Source.ShouldBe("Uploaded");
        document.Status.ShouldBe("Failed");
        document.Failure.ShouldBe(new DocumentFailureResponse(
            DocumentErrors.ProcessingError.Code, DocumentErrors.ProcessingError.Message));
    }

    [Fact]
    public async Task A_ready_document_reports_its_format_and_chunk_count()
    {
        Project project = ProjectBuilder.Valid();
        RequirementsDocument ready = DocumentBuilder.In(project.Id, DocumentStatus.Ready);
        _projects.FindAsync(project.Id, Arg.Any<CancellationToken>()).Returns(project);
        _documents.ListForProjectAsync(project.Id, Arg.Any<CancellationToken>()).Returns([ready]);

        Result<ProjectDetailResponse> result = await _handler.HandleAsync(
            new GetProjectQuery(project.Id.Value), TestContext.Current.CancellationToken);

        DocumentResponse document = result.Value.Documents.ShouldHaveSingleItem();
        document.Format.ShouldBe("Markdown");
        document.ChunkCount.ShouldBe(3);
        document.Failure.ShouldBeNull();
    }

    [Fact]
    public async Task An_unknown_project_returns_not_found_and_reads_no_documents()
    {
        Result<ProjectDetailResponse> result = await _handler.HandleAsync(
            new GetProjectQuery(ProjectId.New().Value), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ProjectErrors.ProjectNotFound);
        await _documents.DidNotReceiveWithAnyArgs().ListForProjectAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task An_empty_project_id_returns_not_found()
    {
        Result<ProjectDetailResponse> result = await _handler.HandleAsync(
            new GetProjectQuery(Guid.Empty), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.NotFound);
    }
}
