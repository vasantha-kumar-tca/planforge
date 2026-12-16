using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Contracts.Repositories.Plans;
using PlanForge.Application.Contracts.Repositories.Projects;
using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Application.Models.Plans;
using PlanForge.Application.Services.Plans;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Services.Plans;

public sealed class ListPlanVersionsHandlerTests
{
    private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
    private readonly IPlanVersionRepository _plans = Substitute.For<IPlanVersionRepository>();
    private readonly IPlanningRunRepository _runs = FakePlanningRunScopes.Empty();
    private readonly ITeamMemberRepository _team = Substitute.For<ITeamMemberRepository>();
    private readonly StoredPlanVersion _first = PlanVersionBuilder.First();
    private readonly ListPlanVersionsHandler _handler;

    public ListPlanVersionsHandlerTests()
    {
        _projects.FindAsync(_first.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(ProjectBuilder.Valid());
        _team.ListAsync(Arg.Any<CancellationToken>()).Returns([]);
        _handler = new ListPlanVersionsHandler(_projects, _plans, _runs, _team);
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
    public async Task A_what_if_version_lists_its_changes_with_member_names_and_placeholder_labels()
    {
        TeamMember rahul = MemberBuilder.Valid("Rahul Mehta");
        _team.ListAsync(Arg.Any<CancellationToken>()).Returns([rahul]);
        Guid placeholderId = Guid.NewGuid();
        PlanVersion second = _first.Version.CreateNextWithWhatIf(
            [WhatIfChange.Leave(rahul.Id.Value, 80m, 2m), WhatIfChange.AddPlaceholder(placeholderId, "Senior Angular", 40m)],
            ProjectBuilder.Now.AddHours(1));
        _plans.ListAsync(_first.Version.ProjectId, Arg.Any<CancellationToken>()).Returns([Entry(second), Entry(_first.Version)]);

        Result<PlanVersionListResponse> result = await ListAsync();

        PlanVersionSummaryResponse summary = result.Value.Versions[0];
        summary.Origin.ShouldBe(PlanVersionOrigin.WhatIf);
        summary.WhatIfChanges.Select(change => change.MemberName).ShouldBe(["Rahul Mehta", "Senior Angular"]);
        summary.WhatIfChanges[0].LeaveHours.ShouldBe(80m);
        result.Value.Versions[1].WhatIfChanges.ShouldBeEmpty();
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

    [Fact]
    public async Task A_version_shows_the_scope_snapshot_of_its_run()
    {
        TeamId platform = TeamId.New();
        PlanningScope scope = PlanningScope.ForTeams([platform], ["Platform"], [new MemberId(PlanVersionBuilder.MemberId)]).Value;
        _runs.FindScopesAsync(Arg.Any<IReadOnlyCollection<PlanningRunId>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<PlanningRunId, PlanningScope> { [_first.Version.RunId] = scope });
        _plans.ListAsync(_first.Version.ProjectId, Arg.Any<CancellationToken>()).Returns([Entry(_first.Version)]);

        Result<PlanVersionListResponse> result = await ListAsync();

        PlanningScopeResponse shown = result.Value.Versions.ShouldHaveSingleItem().Scope;
        shown.Mode.ShouldBe("Teams");
        shown.TeamIds.ShouldBe([platform.Value]);
        shown.TeamNames.ShouldBe(["Platform"]);
    }

    [Fact]
    public async Task A_version_whose_run_has_no_scope_on_record_reads_as_the_entire_pool()
    {
        _plans.ListAsync(_first.Version.ProjectId, Arg.Any<CancellationToken>()).Returns([Entry(_first.Version)]);

        Result<PlanVersionListResponse> result = await ListAsync();

        PlanningScopeResponse shown = result.Value.Versions.ShouldHaveSingleItem().Scope;
        shown.Mode.ShouldBe("EntirePool");
        shown.TeamIds.ShouldBeEmpty();
        shown.TeamNames.ShouldBeEmpty();
    }

    private static PlanVersionHistoryEntry Entry(PlanVersion version) =>
        new(
            version.Id,
            version.RunId,
            version.Number,
            version.CreatedAt,
            version.BasedOnVersionId,
            version.RestoredFrom,
            version.EstimateChange,
            version.PinChanges?.Count ?? 0,
            version.AppliedSuggestionId,
            version.WhatIfChanges);

    private Task<Result<PlanVersionListResponse>> ListAsync() => _handler.HandleAsync(
        new ListPlanVersionsQuery(_first.Version.ProjectId.Value), TestContext.Current.CancellationToken);
}
