using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Contracts.Repositories.Plans;
using ReqMapper.Application.Contracts.Repositories.Projects;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Application.Services.Plans;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.Plans;

public sealed class ListPlanVersionsHandlerTests
{
    private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
    private readonly IPlanVersionRepository _plans = Substitute.For<IPlanVersionRepository>();
    private readonly StoredPlanVersion _first = PlanVersionBuilder.First();
    private readonly ListPlanVersionsHandler _handler;

    public ListPlanVersionsHandlerTests()
    {
        _projects.FindAsync(_first.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(ProjectBuilder.Valid());
        _handler = new ListPlanVersionsHandler(_projects, _plans);
    }

    [Fact]
    public async Task Versions_are_listed_as_the_repository_returns_them_with_only_the_latest_marked_current()
    {
        PlanVersion second = _first.Version.CreateNext(new EstimateChange("T1", 20m, 30m), ProjectBuilder.Now.AddHours(1));
        PlanVersion third = second.CreateNextWithPins([new PinChange("T1", null, PlanVersionBuilder.MemberId)], "SG1", ProjectBuilder.Now.AddHours(2));
        PlanVersion fourth = third.CreateRestoredFrom(_first.Version, ProjectBuilder.Now.AddHours(3));
        _plans.ListAsync(_first.Version.ProjectId, Arg.Any<CancellationToken>()).Returns([Entry(fourth), Entry(third), Entry(second), Entry(_first.Version)]);

        Result<PlanVersionListResponse> result = await ListAsync();

        IReadOnlyList<PlanVersionSummaryResponse> versions = result.Value.Versions;
        versions.Select(version => version.Number).ShouldBe([4, 3, 2, 1]);
        versions.Select(version => version.IsCurrent).ShouldBe([true, false, false, false]);
        versions.Select(version => version.Origin).ShouldBe(
            [PlanVersionOrigin.Restore, PlanVersionOrigin.AppliedSuggestion, PlanVersionOrigin.EstimateEdit, PlanVersionOrigin.PlanningRun]);
        versions[0].RestoredFromVersionNumber.ShouldBe(1);
        versions[0].BasedOnVersionNumber.ShouldBe(3);
        versions[1].PinChangeCount.ShouldBe(1);
        versions[1].AppliedSuggestionId.ShouldBe("SG1");
        versions[2].EstimateChange.ShouldBe(new EstimateChangeResponse("T1", 20m, 30m));
        versions[3].BasedOnVersionNumber.ShouldBeNull();
        versions[3].PinChangeCount.ShouldBe(0);
        versions[3].VersionId.ShouldBe(_first.Version.Id.Value);
        versions[3].CreatedAt.ShouldBe(ProjectBuilder.Now);
    }

    [Fact]
    public async Task A_project_without_a_plan_has_an_empty_list()
    {
        _plans.ListAsync(_first.Version.ProjectId, Arg.Any<CancellationToken>()).Returns([]);

        Result<PlanVersionListResponse> result = await ListAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.Versions.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_project_that_does_not_exist_is_not_found()
    {
        Result<PlanVersionListResponse> result = await _handler.HandleAsync(
            new ListPlanVersionsQuery(Guid.NewGuid()), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ProjectErrors.ProjectNotFound);
        await _plans.DidNotReceive().ListAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>());
    }

    private static PlanVersionHistoryEntry Entry(PlanVersion version) =>
        new(
            version.Id,
            version.Number,
            version.CreatedAt,
            version.BasedOnVersionId,
            version.RestoredFrom,
            version.EstimateChange,
            version.PinChanges?.Count ?? 0,
            version.AppliedSuggestionId);

    private Task<Result<PlanVersionListResponse>> ListAsync() => _handler.HandleAsync(
        new ListPlanVersionsQuery(_first.Version.ProjectId.Value), TestContext.Current.CancellationToken);
}
