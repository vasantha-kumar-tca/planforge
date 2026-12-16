using Microsoft.Extensions.Time.Testing;
using PlanForge.Application.Contracts.Repositories.Documents;
using PlanForge.Application.Contracts.Repositories.Projects;
using PlanForge.Application.Models.Projects;
using PlanForge.Application.Services.Projects;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Services.Projects;

public sealed class UpdateProjectHandlerTests
{
    private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
    private readonly IRequirementsDocumentRepository _documents = Substitute.For<IRequirementsDocumentRepository>();
    private readonly FakeTimeProvider _time = new(ProjectBuilder.Now.AddDays(1));
    private readonly UpdateProjectHandler _handler;

    public UpdateProjectHandlerTests() => _handler = new UpdateProjectHandler(_projects, _documents, _time);

    [Fact]
    public async Task A_valid_update_changes_the_project_stamps_the_time_and_saves()
    {
        Project project = ProjectBuilder.Valid();
        RequirementsDocument document = DocumentBuilder.In(project.Id, DocumentStatus.Ready);
        _projects.FindAsync(project.Id, Arg.Any<CancellationToken>()).Returns(project);
        _documents.ListForProjectAsync(project.Id, Arg.Any<CancellationToken>()).Returns([document]);

        Result<ProjectDetailResponse> result = await _handler.HandleAsync(
            new UpdateProjectCommand(project.Id.Value, new ProjectRequest("Renamed", 20)),
            TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Name.ShouldBe("Renamed");
        result.Value.DurationWeeks.ShouldBe(20);
        result.Value.CreatedAt.ShouldBe(ProjectBuilder.Now);
        result.Value.UpdatedAt.ShouldBe(_time.GetUtcNow());
        result.Value.Documents.ShouldHaveSingleItem().Id.ShouldBe(document.Id.Value);
        await _projects.Received(1).SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task An_invalid_update_returns_every_error_and_leaves_the_project_unchanged()
    {
        Project project = ProjectBuilder.Valid("Original", 12);
        _projects.FindAsync(project.Id, Arg.Any<CancellationToken>()).Returns(project);

        Result<ProjectDetailResponse> result = await _handler.HandleAsync(
            new UpdateProjectCommand(project.Id.Value, new ProjectRequest(" ", 0)),
            TestContext.Current.CancellationToken);

        result.Errors.ShouldBe([ProjectErrors.NameRequired, ProjectErrors.DurationWeeksOutOfRange]);
        project.Name.ShouldBe("Original");
        project.DurationWeeks.ShouldBe(12);
        await _projects.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_project_returns_not_found_and_saves_nothing()
    {
        Result<ProjectDetailResponse> result = await _handler.HandleAsync(
            new UpdateProjectCommand(ProjectId.New().Value, new ProjectRequest("Name", 4)),
            TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ProjectErrors.ProjectNotFound);
        await _projects.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_empty_project_id_returns_not_found()
    {
        Result<ProjectDetailResponse> result = await _handler.HandleAsync(
            new UpdateProjectCommand(Guid.Empty, new ProjectRequest("Name", 4)),
            TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.NotFound);
    }
}
