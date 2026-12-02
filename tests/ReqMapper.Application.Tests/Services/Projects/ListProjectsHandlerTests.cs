using ReqMapper.Application.Contracts.Models.Projects;
using ReqMapper.Application.Contracts.Repositories.Projects;
using ReqMapper.Application.Models.Projects;
using ReqMapper.Application.Services.Projects;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Projects;

namespace ReqMapper.Application.Tests.Services.Projects;

public sealed class ListProjectsHandlerTests
{
    private readonly IProjectRepository _repository = Substitute.For<IProjectRepository>();
    private readonly ListProjectsHandler _handler;

    public ListProjectsHandlerTests() => _handler = new ListProjectsHandler(_repository);

    [Fact]
    public async Task Projects_are_listed_by_name_ignoring_case()
    {
        _repository.ListAsync(Arg.Any<CancellationToken>()).Returns(
        [
            new ProjectListing(ProjectBuilder.Valid("beta"), 0),
            new ProjectListing(ProjectBuilder.Valid("Zulu"), 0),
            new ProjectListing(ProjectBuilder.Valid("Alpha"), 0),
        ]);

        IReadOnlyList<ProjectSummaryResponse> result = await _handler.HandleAsync(TestContext.Current.CancellationToken);

        result.Select(project => project.Name).ShouldBe(["Alpha", "beta", "Zulu"]);
    }

    [Fact]
    public async Task Projects_with_the_same_name_are_listed_by_id()
    {
        Project first = ProjectBuilder.Valid("Same");
        Project second = ProjectBuilder.Valid("Same");
        (first, second) = first.Id.Value.CompareTo(second.Id.Value) < 0 ? (first, second) : (second, first);
        _repository.ListAsync(Arg.Any<CancellationToken>()).Returns(
            [new ProjectListing(second, 0), new ProjectListing(first, 0)]);

        IReadOnlyList<ProjectSummaryResponse> result = await _handler.HandleAsync(TestContext.Current.CancellationToken);

        result.Select(project => project.Id).ShouldBe([first.Id.Value, second.Id.Value]);
    }

    [Fact]
    public async Task Each_summary_carries_the_document_count_and_project_data()
    {
        Project project = ProjectBuilder.Valid("Billing", 8);
        _repository.ListAsync(Arg.Any<CancellationToken>()).Returns([new ProjectListing(project, 3)]);

        IReadOnlyList<ProjectSummaryResponse> result = await _handler.HandleAsync(TestContext.Current.CancellationToken);

        ProjectSummaryResponse summary = result.ShouldHaveSingleItem();
        summary.Id.ShouldBe(project.Id.Value);
        summary.Name.ShouldBe("Billing");
        summary.DurationWeeks.ShouldBe(8);
        summary.DocumentCount.ShouldBe(3);
        summary.CreatedAt.ShouldBe(project.CreatedAt);
        summary.UpdatedAt.ShouldBe(project.UpdatedAt);
    }

    [Fact]
    public async Task No_projects_gives_an_empty_list()
    {
        _repository.ListAsync(Arg.Any<CancellationToken>()).Returns([]);

        IReadOnlyList<ProjectSummaryResponse> result = await _handler.HandleAsync(TestContext.Current.CancellationToken);

        result.ShouldBeEmpty();
    }
}
