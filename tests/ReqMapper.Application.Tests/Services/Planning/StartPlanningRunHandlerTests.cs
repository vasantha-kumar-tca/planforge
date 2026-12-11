using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Repositories.Documents;
using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Application.Contracts.Repositories.Projects;
using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Helpers.Planning;
using ReqMapper.Application.Models.Planning;
using ReqMapper.Application.Services.Planning;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.Planning;

public sealed class StartPlanningRunHandlerTests
{
    private const int Parallelism = 4;

    private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
    private readonly IRequirementsDocumentRepository _documents = Substitute.For<IRequirementsDocumentRepository>();
    private readonly IPlanningRunRepository _runs = Substitute.For<IPlanningRunRepository>();
    private readonly RecordingPlanningJobScheduler _scheduler = new();
    private readonly IPlanningWorkflow _workflow = Substitute.For<IPlanningWorkflow>();
    private readonly RecordingPlanningProgressPublisher _published = new();
    private readonly ITeamRepository _teams = Substitute.For<ITeamRepository>();
    private readonly ITeamMemberRepository _teamMembers = Substitute.For<ITeamMemberRepository>();
    private readonly List<Team> _knownTeams = [];
    private readonly Project _project = ProjectBuilder.Valid();
    private readonly StartPlanningRunHandler _handler;

    public StartPlanningRunHandlerTests()
    {
        _workflow.TopologyVersion.Returns(PlanningRunBuilder.TopologyVersion);
        _projects.FindAsync(_project.Id, Arg.Any<CancellationToken>()).Returns(_project);
        _runs.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(true);
        _teams.ListByIdsAsync(Arg.Any<IReadOnlyList<TeamId>>(), Arg.Any<CancellationToken>())
            .Returns(call => [.. _knownTeams.Where(team => call.Arg<IReadOnlyList<TeamId>>().Contains(team.Id))]);
        _handler = new StartPlanningRunHandler(
            _projects, _documents, _runs, _scheduler, _workflow, PlanningRunPresenterBuilder.Create(_runs, _published),
            new PlanningScopeResolver(_teams, _teamMembers), new PlanningRunSettings(Parallelism, 3), TimeProvider.System);
    }

    [Fact]
    public async Task A_run_snapshots_only_the_ready_documents_and_queues_a_start_job()
    {
        RequirementsDocument ready = DocumentBuilder.In(_project.Id, DocumentStatus.Ready);
        RequirementsDocument chunking = DocumentBuilder.In(_project.Id, DocumentStatus.Chunking);
        RequirementsDocument failed = DocumentBuilder.In(_project.Id, DocumentStatus.Failed);
        GivenDocuments(ready, chunking, failed);
        PlanningRun? added = null;
        _runs.When(runs => runs.Add(Arg.Any<PlanningRun>())).Do(call => added = call.Arg<PlanningRun>());

        Result<StartPlanningRunResponse> result = await StartAsync();

        result.IsSuccess.ShouldBeTrue();
        added.ShouldNotBeNull();
        added.DocumentIds.ShouldBe([ready.Id]);
        added.MapParallelism.ShouldBe(Parallelism);
        added.TopologyVersion.ShouldBe(PlanningRunBuilder.TopologyVersion);
        result.Value.RunId.ShouldBe(added.Id.Value);
        _scheduler.Jobs.ShouldBe([new PlanningJob(added.Id, added.OwnerId, PlanningJobKind.Start)]);
    }

    [Fact]
    public async Task The_new_run_is_published_to_the_watchers_as_running()
    {
        GivenDocuments(DocumentBuilder.In(_project.Id, DocumentStatus.Ready));

        await StartAsync();

        PlanningRunResponse published = _published.Published.ShouldHaveSingleItem();
        published.Status.ShouldBe(nameof(PlanningRunStatus.Running));
        published.ProjectId.ShouldBe(_project.Id.Value);
    }

    [Fact]
    public async Task The_run_is_saved_before_its_job_is_queued()
    {
        GivenDocuments(DocumentBuilder.In(_project.Id, DocumentStatus.Ready));
        int savesWhenScheduled = -1;
        int saves = 0;
        _runs.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            saves++;
            return Task.FromResult(true);
        });
        _scheduler.OnScheduled = () => savesWhenScheduled = saves;

        await StartAsync();

        savesWhenScheduled.ShouldBe(1);
    }

    [Fact]
    public async Task A_start_that_loses_the_race_for_the_running_slot_is_a_conflict_and_queues_nothing()
    {
        GivenDocuments(DocumentBuilder.In(_project.Id, DocumentStatus.Ready));
        _runs.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(false);

        Result<StartPlanningRunResponse> result = await StartAsync();

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunAlreadyActive);
        _scheduler.Jobs.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_project_without_ready_documents_is_unprocessable_and_nothing_is_saved_or_queued()
    {
        GivenDocuments(DocumentBuilder.In(_project.Id, DocumentStatus.Extracting));

        Result<StartPlanningRunResponse> result = await StartAsync();

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.NoReadyDocuments);
        _runs.DidNotReceiveWithAnyArgs().Add(default!);
        _scheduler.Jobs.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_project_that_already_has_a_running_run_is_a_conflict()
    {
        GivenDocuments(DocumentBuilder.In(_project.Id, DocumentStatus.Ready));
        _runs.HasRunningRunAsync(_project.Id, Arg.Any<CancellationToken>()).Returns(true);

        Result<StartPlanningRunResponse> result = await StartAsync();

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunAlreadyActive);
        _runs.DidNotReceiveWithAnyArgs().Add(default!);
        _scheduler.Jobs.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_unknown_project_is_not_found()
    {
        Result<StartPlanningRunResponse> result = await _handler.HandleAsync(
            new StartPlanningRunCommand(ProjectId.New().Value), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ProjectErrors.ProjectNotFound);
        _runs.DidNotReceiveWithAnyArgs().Add(default!);
    }

    private async Task<PlanningRun> StartedRunAsync(StartPlanningRunRequest? request)
    {
        GivenDocuments(DocumentBuilder.In(_project.Id, DocumentStatus.Ready));
        PlanningRun? added = null;
        _runs.When(runs => runs.Add(Arg.Any<PlanningRun>())).Do(call => added = call.Arg<PlanningRun>());

        Result<StartPlanningRunResponse> result = await StartAsync(request);

        result.IsSuccess.ShouldBeTrue();
        return added.ShouldNotBeNull();
    }

    private Team GivenTeamWithMembers(string name, int memberCount)
    {
        Team team = Team.Create(MemberBuilder.Owner, TeamName.Create(name).Value);
        _knownTeams.Add(team);
        _teamMembers.ListByTeamAsync(team.Id, Arg.Any<CancellationToken>()).Returns([.. Enumerable.Range(0, memberCount).Select(_ => MemberBuilder.Valid())]);
        return team;
    }

    [Fact]
    public async Task A_start_without_a_body_plans_for_the_entire_pool()
    {
        PlanningRun run = await StartedRunAsync(null);

        run.Scope.ShouldBe(PlanningScope.EntirePool);
    }

    [Theory]
    [InlineData("EntirePool", PlanningScopeMode.EntirePool)]
    [InlineData("BestTechnology", PlanningScopeMode.BestTechnology)]
    public async Task A_start_with_a_pool_wide_mode_snapshots_that_mode(string mode, PlanningScopeMode expected)
    {
        PlanningRun run = await StartedRunAsync(new StartPlanningRunRequest(mode, null));

        run.Scope.Mode.ShouldBe(expected);
        run.Scope.TeamIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_start_with_teams_snapshots_the_team_names_and_their_members()
    {
        Team platform = GivenTeamWithMembers("Platform", 2);
        Team data = GivenTeamWithMembers("Data", 1);

        PlanningRun run = await StartedRunAsync(new StartPlanningRunRequest("Teams", [platform.Id.Value, data.Id.Value]));

        run.Scope.Mode.ShouldBe(PlanningScopeMode.Teams);
        run.Scope.TeamNames.ShouldBe(["Platform", "Data"]);
        run.Scope.MemberIds.Count.ShouldBe(3);
    }

    [Fact]
    public async Task The_snapshot_keeps_the_team_name_when_the_team_is_renamed_afterwards()
    {
        Team platform = GivenTeamWithMembers("Platform", 1);
        PlanningRun run = await StartedRunAsync(new StartPlanningRunRequest("Teams", [platform.Id.Value]));

        platform.Rename(TeamName.Create("Core").Value);

        run.Scope.TeamNames.ShouldBe(["Platform"]);
    }

    [Fact]
    public async Task A_team_without_members_rejects_the_start_and_creates_no_run()
    {
        Team empty = GivenTeamWithMembers("Empty", 0);
        GivenDocuments(DocumentBuilder.In(_project.Id, DocumentStatus.Ready));

        Result<StartPlanningRunResponse> result = await StartAsync(new StartPlanningRunRequest("Teams", [empty.Id.Value]));

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.ScopeHasNoMembers(["Empty"]));
        _runs.DidNotReceiveWithAnyArgs().Add(default!);
        _scheduler.Jobs.ShouldBeEmpty();
    }

    [Fact]
    public async Task One_empty_team_among_the_picked_teams_rejects_the_start()
    {
        Team platform = GivenTeamWithMembers("Platform", 2);
        Team empty = GivenTeamWithMembers("Empty", 0);
        GivenDocuments(DocumentBuilder.In(_project.Id, DocumentStatus.Ready));

        Result<StartPlanningRunResponse> result = await StartAsync(new StartPlanningRunRequest("Teams", [platform.Id.Value, empty.Id.Value]));

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.ScopeHasNoMembers(["Empty"]));
        _runs.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task The_teams_mode_without_teams_is_rejected()
    {
        GivenDocuments(DocumentBuilder.In(_project.Id, DocumentStatus.Ready));

        Result<StartPlanningRunResponse> result = await StartAsync(new StartPlanningRunRequest("Teams", []));

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.ScopeNeedsTeams);
        _runs.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task An_unknown_team_is_rejected_naming_the_id()
    {
        Guid unknown = Guid.NewGuid();
        GivenDocuments(DocumentBuilder.In(_project.Id, DocumentStatus.Ready));

        Result<StartPlanningRunResponse> result = await StartAsync(new StartPlanningRunRequest("Teams", [unknown]));

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.ScopeTeamNotFound(unknown));
        _runs.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task Teams_with_a_pool_wide_mode_are_rejected()
    {
        GivenDocuments(DocumentBuilder.In(_project.Id, DocumentStatus.Ready));

        Result<StartPlanningRunResponse> result = await StartAsync(new StartPlanningRunRequest("EntirePool", [Guid.NewGuid()]));

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.ScopeTeamsNotAllowed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Everything")]
    [InlineData("1")]
    [InlineData("EntirePool,Teams")]
    public async Task An_unknown_mode_is_rejected(string mode)
    {
        GivenDocuments(DocumentBuilder.In(_project.Id, DocumentStatus.Ready));

        Result<StartPlanningRunResponse> result = await StartAsync(new StartPlanningRunRequest(mode, null));

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.ScopeModeInvalid);
    }

    [Fact]
    public async Task The_mode_name_is_accepted_in_any_case()
    {
        PlanningRun run = await StartedRunAsync(new StartPlanningRunRequest("bestTECHNOLOGY", null));

        run.Scope.Mode.ShouldBe(PlanningScopeMode.BestTechnology);
    }

    [Fact]
    public async Task An_empty_team_id_is_reported_as_an_unknown_team_not_an_error()
    {
        GivenDocuments(DocumentBuilder.In(_project.Id, DocumentStatus.Ready));

        Result<StartPlanningRunResponse> result = await StartAsync(new StartPlanningRunRequest("Teams", [Guid.Empty]));

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.ScopeTeamNotFound(Guid.Empty));
    }

    [Fact]
    public async Task The_picked_teams_are_loaded_in_one_query()
    {
        Team platform = GivenTeamWithMembers("Platform", 1);
        Team data = GivenTeamWithMembers("Data", 1);
        GivenDocuments(DocumentBuilder.In(_project.Id, DocumentStatus.Ready));

        await StartAsync(new StartPlanningRunRequest("Teams", [platform.Id.Value, data.Id.Value]));

        await _teams.Received(1).ListByIdsAsync(Arg.Any<IReadOnlyList<TeamId>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Exactly_the_most_teams_a_run_can_pick_is_accepted()
    {
        Guid[] ids = [.. Enumerable.Range(0, ResourcePoolLimits.MaxTeamsPerPlanningRun).Select(index => GivenTeamWithMembers($"Team {index}", 1).Id.Value)];

        PlanningRun run = await StartedRunAsync(new StartPlanningRunRequest("Teams", ids));

        run.Scope.TeamIds.Count.ShouldBe(ResourcePoolLimits.MaxTeamsPerPlanningRun);
    }

    [Fact]
    public async Task One_team_more_than_the_limit_is_rejected_before_any_team_is_loaded()
    {
        GivenDocuments(DocumentBuilder.In(_project.Id, DocumentStatus.Ready));
        Guid[] ids = [.. Enumerable.Range(0, ResourcePoolLimits.MaxTeamsPerPlanningRun + 1).Select(_ => Guid.NewGuid())];

        Result<StartPlanningRunResponse> result = await StartAsync(new StartPlanningRunRequest("Teams", ids));

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.ScopeTooManyTeams);
        await _teams.DidNotReceive().ListByIdsAsync(Arg.Any<IReadOnlyList<TeamId>>(), Arg.Any<CancellationToken>());
    }

    private void GivenDocuments(params RequirementsDocument[] documents) =>
        _documents.ListForProjectAsync(_project.Id, Arg.Any<CancellationToken>()).Returns(documents);

    private Task<Result<StartPlanningRunResponse>> StartAsync(StartPlanningRunRequest? request = null) =>
        _handler.HandleAsync(new StartPlanningRunCommand(_project.Id.Value, request), TestContext.Current.CancellationToken);
}
