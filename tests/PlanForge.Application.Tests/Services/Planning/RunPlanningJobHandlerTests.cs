using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using NSubstitute.ExceptionExtensions;
using PlanForge.Agents.Abstractions;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Abstractions.Risk;
using PlanForge.Agents.Abstractions.Streaming;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Contracts.Repositories.Plans;
using PlanForge.Application.Contracts.Repositories.Projects;
using PlanForge.Application.Services.Planning;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;
using DomainMemberId = PlanForge.Domain.ResourcePool.MemberId;
using DomainRunId = PlanForge.Domain.Planning.PlanningRunId;
using DomainReason = PlanForge.Domain.Planning.ClarificationReason;
using LibraryReason = PlanForge.Agents.Abstractions.Planning.ClarificationReason;
using LibraryRunId = PlanForge.Agents.Abstractions.Planning.PlanningRunId;

namespace PlanForge.Application.Tests.Services.Planning;

public sealed class RunPlanningJobHandlerTests
{
    private readonly IPlanningRunRepository _runs = Substitute.For<IPlanningRunRepository>();
    private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
    private readonly IPlanVersionRepository _plans = Substitute.For<IPlanVersionRepository>();
    private readonly IPlanningWorkflow _workflow = Substitute.For<IPlanningWorkflow>();
    private readonly IRiskReviewer _riskReviewer = Substitute.For<IRiskReviewer>();
    private readonly IPlanRiskAnalyzer _analyzer = PlanRiskFinderBuilder.AnalyzerFinding(PlanRiskFinderBuilder.NoFindings);
    private readonly RecordingLogger<RunPlanningJobHandler> _logger = new();
    private readonly RecordingPlanningProgressPublisher _published = new();
    private readonly Project _project = ProjectBuilder.Valid(durationWeeks: 9);
    private readonly PlanningRun _run;
    private readonly RunPlanningJobHandler _handler;

    public RunPlanningJobHandlerTests()
    {
        _run = PlanningRunBuilder.Running(_project.Id);
        _runs.FindAsync(_run.Id, Arg.Any<CancellationToken>()).Returns(_run);
        _runs.ReloadAsync(_run.Id, Arg.Any<CancellationToken>()).Returns(_run);
        _projects.FindAsync(_project.Id, Arg.Any<CancellationToken>()).Returns(_project);
        _runs.SaveFinishedRunAsync(_run.Id, Arg.Any<CancellationToken>()).Returns(true);
        GivenRiskReview(new RiskReviewResult(RiskReviewOutcome.Completed, new RiskReview([])));
        _plans.NextNumberAsync(_project.Id, Arg.Any<CancellationToken>()).Returns(1);
        _handler = new RunPlanningJobHandler(
            _runs,
            _projects,
            _plans,
            _workflow,
            PlanningUpdates.Policy,
            _riskReviewer,
            PlanRiskFinderBuilder.Create(_analyzer),
            PlanningRunPresenterBuilder.Create(_runs, _published),
            new FakeTimeProvider(),
            _logger);
    }

    [Fact]
    public async Task A_start_job_hands_the_run_snapshot_to_the_workflow()
    {
        StartPlanning? seen = null;
        _workflow.StartAsync(Arg.Do<StartPlanning>(request => seen = request), Arg.Any<CancellationToken>())
            .Returns(PlanningUpdates.Stream([PlanningUpdates.Progress(1, 2)]));

        await RunAsync(PlanningJobKind.Start);

        seen.ShouldNotBeNull();
        seen.RunId.Value.ShouldBe(_run.Id.Value);
        seen.Project.ProjectId.ShouldBe(_project.Id.Value);
        seen.Project.DocumentIds.ShouldBe(_run.DocumentIds.Select(id => id.Value));
        seen.ProjectWeeks.ShouldBe(9);
        seen.MapParallelism.ShouldBe(_run.MapParallelism);
        seen.Policy.ShouldBe(PlanningUpdates.Policy);
    }

    [Fact]
    public async Task A_start_job_of_an_entire_pool_run_asks_for_every_member()
    {
        StartPlanning seen = await StartedWithScopeAsync(PlanningScope.EntirePool);

        seen.Scope.ShouldBe(PlanningPoolScope.EntirePool);
    }

    [Fact]
    public async Task A_start_job_of_a_best_technology_run_asks_for_the_best_technical_fit_over_every_member()
    {
        StartPlanning seen = await StartedWithScopeAsync(PlanningScope.BestTechnology);

        seen.Scope.MemberIds.ShouldBeNull();
        seen.Scope.Strategy.ShouldBe(BlueprintStrategy.BestTechnicalFit);
    }

    [Fact]
    public async Task A_start_job_of_a_teams_run_asks_for_exactly_the_snapshot_members_and_prefers_pool_skills()
    {
        DomainMemberId first = DomainMemberId.New();
        DomainMemberId second = DomainMemberId.New();
        PlanningScope scope = PlanningScope.ForTeams([Domain.ResourcePool.TeamId.New()], ["Platform"], [first, second]).Value;

        StartPlanning seen = await StartedWithScopeAsync(scope);

        seen.Scope.MemberIds.ShouldNotBeNull().Select(id => id.Value).ShouldBe([first.Value, second.Value]);
        seen.Scope.Strategy.ShouldBe(BlueprintStrategy.PreferPoolSkills);
    }

    private async Task<StartPlanning> StartedWithScopeAsync(PlanningScope scope)
    {
        PlanningRun run = PlanningRunBuilder.Running(_project.Id, scope: scope);
        _runs.FindAsync(run.Id, Arg.Any<CancellationToken>()).Returns(run);
        StartPlanning? seen = null;
        _workflow.StartAsync(Arg.Do<StartPlanning>(request => seen = request), Arg.Any<CancellationToken>())
            .Returns(PlanningUpdates.Stream([PlanningUpdates.Progress(1, 2)]));

        await _handler.HandleAsync(new RunPlanningJobCommand(run.Id.Value, PlanningJobKind.Start, null), TestContext.Current.CancellationToken);

        return seen.ShouldNotBeNull();
    }

    [Fact]
    public async Task Progress_is_recorded_saved_and_published_for_every_update()
    {
        GivenUpdates(PlanningUpdates.Progress(1, 4), PlanningUpdates.Progress(2, 4));

        await RunAsync(PlanningJobKind.Start);

        _run.ChunksAnalysed.ShouldBe(2);
        _run.ChunkTotal.ShouldBe(4);
        await _runs.Received(3).SaveChangesAsync(Arg.Any<CancellationToken>());
        _published.Published.Select(run => run.ChunksAnalysed).ShouldBe([1, 2, 2]);
    }

    [Fact]
    public async Task Draft_text_is_published_to_the_watchers_and_nothing_is_saved_for_it()
    {
        GivenUpdates(
            new AgentTextWritten(PlanningStage.DecomposingTasks, new AgentTextUpdate("TaskDecomposer", 2, 3, "Set up CI")),
            new BlueprintAwaitingReview(PlanningUpdates.Blueprint));

        await RunAsync(PlanningJobKind.Start);

        (DomainRunId runId, AgentTextResponse text) = _published.Texts.ShouldHaveSingleItem();
        runId.ShouldBe(_run.Id);
        text.ShouldBe(new AgentTextResponse("DecomposingTasks", "TaskDecomposer", 2, 3, "Set up CI"));
        _published.Published.ShouldHaveSingleItem().Status.ShouldBe(nameof(PlanningRunStatus.AwaitingBlueprintReview));
        _run.ChunksAnalysed.ShouldBe(0);
        _runs.DidNotReceiveWithAnyArgs().AddDigest(default, default!);
    }

    [Fact]
    public async Task A_step_warning_is_recorded_saved_and_published_with_its_message()
    {
        GivenUpdates(
            new StepWarning(PlanningStage.DesigningBlueprint, AgentNames.SolutionArchitect, WarningCode.ExternalToolsUnavailable),
            new BlueprintAwaitingReview(PlanningUpdates.Blueprint));

        await RunAsync(PlanningJobKind.Start);

        _run.Warnings.ShouldBe([new PlanningRunWarning(PlanningRunStage.DesigningBlueprint, PlanningWarningCode.ExternalToolsUnavailable)]);
        PlanningRunResponse warned = _published.Published.First(run => run.Warnings.Count > 0);
        PlanningWarningResponse warning = warned.Warnings.ShouldHaveSingleItem();
        warning.Stage.ShouldBe(nameof(PlanningRunStage.DesigningBlueprint));
        warning.Code.ShouldBe(nameof(PlanningWarningCode.ExternalToolsUnavailable));
        warning.Message.ShouldContain("designing the blueprint");
    }

    [Fact]
    public async Task A_step_warning_for_a_run_that_is_no_longer_running_returns_that_failure_and_records_nothing()
    {
        _run.Fail("Cancelled", "Stopped by the user.", ProjectBuilder.Now);
        GivenUpdates(new StepWarning(PlanningStage.DesigningBlueprint, AgentNames.SolutionArchitect, WarningCode.ExternalToolsUnavailable));

        Result result = await RunAsync(PlanningJobKind.Start);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.Conflict);
        _run.Warnings.ShouldBeEmpty();
    }

    [Fact]
    public async Task The_same_step_warning_twice_is_kept_once()
    {
        StepWarning warning = new(PlanningStage.DesigningBlueprint, AgentNames.SolutionArchitect, WarningCode.ExternalToolsUnavailable);
        GivenUpdates(warning, warning, new BlueprintAwaitingReview(PlanningUpdates.Blueprint));

        await RunAsync(PlanningJobKind.Start);

        _run.Warnings.Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_risk_review_that_ran_without_its_external_tools_leaves_a_reviewing_risks_warning_and_the_plan_is_saved()
    {
        GivenFindings();
        GivenRiskReview(new RiskReviewResult(RiskReviewOutcome.Completed, new RiskReview([])) { ExternalToolsUnavailable = true });
        GivenDecisionStream(new BlueprintApproved(PlanningUpdates.Blueprint), new PlanProposed(PlanningUpdates.Proposal));

        await RunAsync(PlanningJobKind.BlueprintDecision, new BlueprintDecision([]));

        _run.Warnings.ShouldBe([new PlanningRunWarning(PlanningRunStage.ReviewingRisks, PlanningWarningCode.ExternalToolsUnavailable)]);
        _published.Published.Last().Status.ShouldBe(nameof(PlanningRunStatus.PlanReady));
        _published.Published.Last().Warnings.ShouldHaveSingleItem().Message.ShouldContain("reviewing risks");
    }

    [Fact]
    public async Task The_digest_is_saved_the_moment_the_analysis_ends()
    {
        GivenUpdates(new RequirementsAnalysed(PlanningUpdates.Digest), new BlueprintAwaitingReview(PlanningUpdates.Blueprint));

        await RunAsync(PlanningJobKind.Start);

        Received.InOrder(() =>
        {
            _runs.AddDigest(_run.Id, PlanningUpdates.Digest);
            _runs.StoreProposedBlueprintAsync(_run.Id, PlanningUpdates.Blueprint, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task A_digest_that_is_already_saved_is_not_saved_again()
    {
        _runs.FindDigestAsync(_run.Id, Arg.Any<CancellationToken>()).Returns(PlanningUpdates.Digest);
        GivenUpdates(new RequirementsAnalysed(PlanningUpdates.Digest), new BlueprintAwaitingReview(PlanningUpdates.Blueprint));

        await RunAsync(PlanningJobKind.Start);

        _runs.DidNotReceiveWithAnyArgs().AddDigest(default, default!);
    }

    [Fact]
    public async Task A_proposed_blueprint_is_stored_and_the_run_waits_for_the_review()
    {
        GivenUpdates(new RequirementsAnalysed(PlanningUpdates.Digest), new BlueprintAwaitingReview(PlanningUpdates.Blueprint));

        Result result = await RunAsync(PlanningJobKind.Start);

        result.IsSuccess.ShouldBeTrue();
        _run.Status.ShouldBe(PlanningRunStatus.AwaitingBlueprintReview);
        await _runs.Received(1).StoreProposedBlueprintAsync(_run.Id, PlanningUpdates.Blueprint, Arg.Any<CancellationToken>());
        _published.Published.Last().Status.ShouldBe(nameof(PlanningRunStatus.AwaitingBlueprintReview));
        await _runs.DidNotReceive().SaveFinishedRunAsync(Arg.Any<DomainRunId>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_run_pauses_only_after_the_update_stream_has_ended_so_a_late_checkpoint_is_written_first()
    {
        List<string> events = [];
        _workflow.StartAsync(Arg.Any<StartPlanning>(), Arg.Any<CancellationToken>())
            .Returns(StreamThatWritesACheckpointAfterTheBlueprint(events));
        _runs.StoreProposedBlueprintAsync(_run.Id, Arg.Any<TechBlueprint>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask)
            .AndDoes(_ => events.Add("blueprint stored and run paused"));

        await RunAsync(PlanningJobKind.Start);

        events.ShouldBe(["blueprint reported", "last checkpoint written", "blueprint stored and run paused"]);
    }

    [Fact]
    public async Task An_approved_blueprint_is_stored_at_once_and_the_run_keeps_running()
    {
        GivenDecisionStream(new StageProgressed(PlanningStage.ApplyingDecision, null, 0, 1), new BlueprintApproved(PlanningUpdates.Blueprint));

        Result result = await RunAsync(PlanningJobKind.BlueprintDecision, new BlueprintDecision([]));

        result.IsSuccess.ShouldBeTrue();
        await _runs.Received(1).StoreApprovedBlueprintAsync(_run.Id, PlanningUpdates.Blueprint, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        await _runs.DidNotReceiveWithAnyArgs().SaveFinishedRunAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task An_approval_that_is_already_stored_is_not_stored_again()
    {
        _runs.FindBlueprintAsync(_run.Id, Arg.Any<CancellationToken>())
            .Returns(new StoredBlueprint(PlanningUpdates.Blueprint, PlanningUpdates.Blueprint, ProjectBuilder.Now));
        GivenDecisionStream(new BlueprintApproved(PlanningUpdates.Blueprint));

        await RunAsync(PlanningJobKind.BlueprintDecision, new BlueprintDecision([]));

        await _runs.DidNotReceiveWithAnyArgs().StoreApprovedBlueprintAsync(default, default!, default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_proposed_plan_becomes_version_one_and_is_saved_with_the_finished_run_in_one_save()
    {
        _plans.NextNumberAsync(_project.Id, Arg.Any<CancellationToken>()).Returns(1);
        GivenDecisionStream(
            new StageProgressed(PlanningStage.AllocatingCapacity, null, 0, 1),
            new BlueprintApproved(PlanningUpdates.Blueprint),
            new PlanProposed(PlanningUpdates.Proposal));

        Result result = await RunAsync(PlanningJobKind.BlueprintDecision, new BlueprintDecision([]));

        result.IsSuccess.ShouldBeTrue();
        _run.Status.ShouldBe(PlanningRunStatus.PlanReady);
        _plans.Received(1).Add(
            Arg.Is<PlanVersion>(version => version.Number == 1 && version.RunId == _run.Id && version.ProjectId == _project.Id),
            Arg.Is<PlanContent>(content => content.ProjectWeeks == 9 && content.Tasks.Count == 1),
            Arg.Any<RiskReview?>());
        Received.InOrder(() =>
        {
            _plans.Add(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<RiskReview?>());
            _runs.SaveFinishedRunAsync(_run.Id, Arg.Any<CancellationToken>());
        });
        _published.Published.Last().Status.ShouldBe(nameof(PlanningRunStatus.PlanReady));
    }

    [Fact]
    public async Task A_plan_with_findings_is_reviewed_while_the_run_is_reviewing_risks_and_the_review_is_saved_with_version_one()
    {
        GivenFindings();
        RiskReview review = new([new RiskNarrative("R1", "Asha is nearly full.", null, null)]);
        GivenRiskReview(new RiskReviewResult(RiskReviewOutcome.Completed, review));
        GivenDecisionStream(new BlueprintApproved(PlanningUpdates.Blueprint), new PlanProposed(PlanningUpdates.Proposal));

        await RunAsync(PlanningJobKind.BlueprintDecision, new BlueprintDecision([]));

        _published.Published.Select(run => run.Stage).ShouldContain(nameof(PlanningRunStage.ReviewingRisks));
        _plans.Received(1).Add(
            Arg.Any<PlanVersion>(),
            Arg.Is<PlanContent>(content => content.RiskPolicy == PlanRiskFinderBuilder.Policy),
            review);
        _published.Published.Last().Status.ShouldBe(nameof(PlanningRunStatus.PlanReady));
    }

    [Fact]
    public async Task A_plan_without_findings_is_saved_without_asking_the_reviewer()
    {
        GivenDecisionStream(new BlueprintApproved(PlanningUpdates.Blueprint), new PlanProposed(PlanningUpdates.Proposal));

        await RunAsync(PlanningJobKind.BlueprintDecision, new BlueprintDecision([]));

        await _riskReviewer.DidNotReceive().ReviewAsync(Arg.Any<RiskReviewRequest>(), Arg.Any<IAgentTextSink?>(), Arg.Any<IExternalToolCallSink?>(), Arg.Any<CancellationToken>());
        _published.Published.Select(run => run.Stage).ShouldNotContain(nameof(PlanningRunStage.ReviewingRisks));
        _plans.Received(1).Add(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), null);
    }

    [Theory]
    [InlineData(RiskReviewOutcome.LlmNotConfigured)]
    [InlineData(RiskReviewOutcome.LlmUnavailable)]
    [InlineData(RiskReviewOutcome.InvalidModelResponse)]
    public async Task A_reviewer_that_cannot_answer_does_not_fail_the_run(RiskReviewOutcome outcome)
    {
        GivenFindings();
        GivenRiskReview(new RiskReviewResult(outcome, null));
        GivenDecisionStream(new BlueprintApproved(PlanningUpdates.Blueprint), new PlanProposed(PlanningUpdates.Proposal));

        Result result = await RunAsync(PlanningJobKind.BlueprintDecision, new BlueprintDecision([]));

        result.IsSuccess.ShouldBeTrue();
        _run.Status.ShouldBe(PlanningRunStatus.PlanReady);
        _plans.Received(1).Add(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), null);
        _logger.Entries.ShouldContain(entry => entry.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task A_run_that_stopped_running_before_its_risks_are_reviewed_returns_that_failure_and_saves_no_plan()
    {
        _analyzer.Analyse(Arg.Any<RiskAnalysisRequest>()).Returns(call =>
        {
            _run.Fail("Cancelled", "Stopped by the user.", ProjectBuilder.Now);
            return OverloadedFindings();
        });
        GivenDecisionStream(new BlueprintApproved(PlanningUpdates.Blueprint), new PlanProposed(PlanningUpdates.Proposal));

        Result result = await RunAsync(PlanningJobKind.BlueprintDecision, new BlueprintDecision([]));

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.Conflict);
        await _riskReviewer.DidNotReceive().ReviewAsync(Arg.Any<RiskReviewRequest>(), Arg.Any<IAgentTextSink?>(), Arg.Any<IExternalToolCallSink?>(), Arg.Any<CancellationToken>());
        _plans.DidNotReceive().Add(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<RiskReview?>());
        await _runs.DidNotReceiveWithAnyArgs().SaveFinishedRunAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_run_resumed_after_a_restart_during_the_risk_review_proposes_the_plan_again_and_saves_version_one_once()
    {
        GivenFindings();
        using var stopping = new CancellationTokenSource();
        _riskReviewer.ReviewAsync(Arg.Any<RiskReviewRequest>(), Arg.Any<IAgentTextSink?>(), Arg.Any<IExternalToolCallSink?>(), Arg.Any<CancellationToken>())
            .Returns(
                async call =>
                {
                    await stopping.CancelAsync();
                    call.Arg<CancellationToken>().ThrowIfCancellationRequested();
                    return new RiskReviewResult(RiskReviewOutcome.Completed, new RiskReview([]));
                },
                _ => Task.FromResult(new RiskReviewResult(RiskReviewOutcome.Completed, new RiskReview([]))));
        GivenDecisionStream(new BlueprintApproved(PlanningUpdates.Blueprint), new PlanProposed(PlanningUpdates.Proposal));
        await Should.ThrowAsync<OperationCanceledException>(() => _handler.HandleAsync(
            new RunPlanningJobCommand(_run.Id.Value, PlanningJobKind.BlueprintDecision, new BlueprintDecision([])), stopping.Token));
        _run.Status.ShouldBe(PlanningRunStatus.Running);
        _run.Stage.ShouldBe(PlanningRunStage.ReviewingRisks);
        _plans.DidNotReceive().Add(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<RiskReview?>());
        _workflow.ResumeAfterInterruptionAsync(Arg.Any<ResumePlanning>(), Arg.Any<CancellationToken>())
            .Returns(_ => PlanningUpdates.Stream([new PlanProposed(PlanningUpdates.Proposal)]));

        Result result = await RunAsync(PlanningJobKind.Resume);

        result.IsSuccess.ShouldBeTrue();
        _run.Status.ShouldBe(PlanningRunStatus.PlanReady);
        _plans.Received(1).Add(Arg.Is<PlanVersion>(version => version.Number == 1), Arg.Any<PlanContent>(), Arg.Any<RiskReview?>());
        await _runs.Received(1).SaveFinishedRunAsync(_run.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_external_call_is_published_to_the_watchers_and_nothing_is_saved_for_it()
    {
        GivenUpdates(
            new ExternalToolCalled(
                PlanningStage.DesigningBlueprint,
                new ExternalToolCallUpdate("SolutionArchitect", "MicrosoftLearn", "MicrosoftLearn_docs_search", 1, ExternalCallStatus.Running, null, "azure hosting")),
            new BlueprintAwaitingReview(PlanningUpdates.Blueprint));

        await RunAsync(PlanningJobKind.Start);

        ExternalCallResponse call = _published.Calls.ShouldHaveSingleItem();
        call.RunId.ShouldBe(_run.Id.Value);
        call.ShouldBe(new ExternalCallResponse(
            _run.Id.Value, "DesigningBlueprint", "SolutionArchitect", "Solution Architect", "MicrosoftLearn", "Microsoft Learn",
            "MicrosoftLearn_docs_search", ExternalToolKind.Search, 1, "Running", null, "azure hosting"));
        _published.Published.ShouldHaveSingleItem().Status.ShouldBe(nameof(PlanningRunStatus.AwaitingBlueprintReview));
        _runs.DidNotReceiveWithAnyArgs().AddDigest(default, default!);
    }

    [Fact]
    public async Task The_reviewers_external_calls_are_published_to_the_run()
    {
        GivenFindings();
        _riskReviewer.ReviewAsync(Arg.Any<RiskReviewRequest>(), Arg.Any<IAgentTextSink?>(), Arg.Any<IExternalToolCallSink?>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                await call.ArgAt<IExternalToolCallSink>(2).CallReportedAsync(
                    new ExternalToolCallUpdate("GapRiskReviewer", "MicrosoftLearn", "MicrosoftLearn_docs_fetch", 2, ExternalCallStatus.Refused, ExternalCallRefusal.UrlNotAllowed, "example.com"),
                    TestContext.Current.CancellationToken);
                return new RiskReviewResult(RiskReviewOutcome.Completed, new RiskReview([]));
            });
        GivenDecisionStream(new BlueprintApproved(PlanningUpdates.Blueprint), new PlanProposed(PlanningUpdates.Proposal));

        await RunAsync(PlanningJobKind.BlueprintDecision, new BlueprintDecision([]));

        ExternalCallResponse call = _published.Calls.ShouldHaveSingleItem();
        call.Stage.ShouldBe(nameof(PlanningRunStage.ReviewingRisks));
        call.AgentDisplayName.ShouldBe("Gap & Risk Reviewer");
        call.ToolKind.ShouldBe(ExternalToolKind.Fetch);
        call.Refusal.ShouldBe("UrlNotAllowed");
        call.Target.ShouldBe("example.com");
    }

    [Fact]
    public async Task The_reviewers_draft_text_is_published_to_the_run()
    {
        GivenFindings();
        _riskReviewer.ReviewAsync(Arg.Any<RiskReviewRequest>(), Arg.Any<IAgentTextSink?>(), Arg.Any<IExternalToolCallSink?>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                await call.ArgAt<IAgentTextSink>(1).WriteAsync(new AgentTextUpdate("GapRiskReviewer", 1, 1, "Asha is nearly full."), TestContext.Current.CancellationToken);
                return new RiskReviewResult(RiskReviewOutcome.Completed, new RiskReview([]));
            });
        GivenDecisionStream(new BlueprintApproved(PlanningUpdates.Blueprint), new PlanProposed(PlanningUpdates.Proposal));

        await RunAsync(PlanningJobKind.BlueprintDecision, new BlueprintDecision([]));

        (_, AgentTextResponse text) = _published.Texts.ShouldHaveSingleItem();
        text.Stage.ShouldBe(nameof(PlanningRunStage.ReviewingRisks));
        text.Text.ShouldBe("Asha is nearly full.");
    }

    [Fact]
    public async Task A_plan_number_taken_by_another_version_is_worked_out_again_and_saved_once_more()
    {
        PlanningRun reloaded = PlanningRunBuilder.Running(_project.Id);
        _runs.FindAsync(Arg.Any<DomainRunId>(), Arg.Any<CancellationToken>()).Returns(_run, reloaded);
        _runs.SaveFinishedRunAsync(Arg.Any<DomainRunId>(), Arg.Any<CancellationToken>()).Returns(false, true);
        _plans.NextNumberAsync(_project.Id, Arg.Any<CancellationToken>()).Returns(1, 2);
        GivenDecisionStream(new BlueprintApproved(PlanningUpdates.Blueprint), new PlanProposed(PlanningUpdates.Proposal));

        Result result = await RunAsync(PlanningJobKind.BlueprintDecision, new BlueprintDecision([]));

        result.IsSuccess.ShouldBeTrue();
        reloaded.Status.ShouldBe(PlanningRunStatus.PlanReady);
        _plans.Received(1).Add(Arg.Is<PlanVersion>(version => version.Number == 1), Arg.Any<PlanContent>(), Arg.Any<RiskReview?>());
        _plans.Received(1).Add(Arg.Is<PlanVersion>(version => version.Number == 2 && version.RunId == reloaded.Id), Arg.Any<PlanContent>(), Arg.Any<RiskReview?>());
        await _runs.Received(2).SaveFinishedRunAsync(Arg.Any<DomainRunId>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_plan_number_taken_twice_fails_the_run_instead_of_retrying_again()
    {
        PlanningRun reloaded = PlanningRunBuilder.Running(_project.Id);
        PlanningRun reloadedAgain = PlanningRunBuilder.Running(_project.Id);
        _runs.FindAsync(Arg.Any<DomainRunId>(), Arg.Any<CancellationToken>()).Returns(_run, reloaded, reloadedAgain);
        _runs.SaveFinishedRunAsync(Arg.Any<DomainRunId>(), Arg.Any<CancellationToken>()).Returns(false);
        _plans.NextNumberAsync(_project.Id, Arg.Any<CancellationToken>()).Returns(1, 2);
        GivenDecisionStream(new BlueprintApproved(PlanningUpdates.Blueprint), new PlanProposed(PlanningUpdates.Proposal));

        Result result = await RunAsync(PlanningJobKind.BlueprintDecision, new BlueprintDecision([]));

        result.IsSuccess.ShouldBeTrue();
        await _runs.Received(2).SaveFinishedRunAsync(Arg.Any<DomainRunId>(), Arg.Any<CancellationToken>());
        reloadedAgain.Status.ShouldBe(PlanningRunStatus.Failed);
        reloadedAgain.Failure.ShouldNotBeNull().Code.ShouldBe(nameof(FailureCode.Unexpected));
        _published.Published.Last().Status.ShouldBe(nameof(PlanningRunStatus.Failed));
    }

    [Fact]
    public async Task A_clarification_ends_the_run_with_its_questions_and_deletes_the_checkpoints_in_one_save()
    {
        GivenUpdates(new ClarificationRequested("A story about heartbreak.", ["Which system should be built?", "Who will use it?"]));

        Result result = await RunAsync(PlanningJobKind.Start);

        result.IsSuccess.ShouldBeTrue();
        _run.Status.ShouldBe(PlanningRunStatus.NeedsClarification);
        _run.Clarification.ShouldNotBeNull().Questions.ShouldBe(["Which system should be built?", "Who will use it?"]);
        await _runs.Received(1).SaveFinishedRunAsync(_run.Id, Arg.Any<CancellationToken>());
        PlanningRunResponse published = _published.Published.Last();
        published.Status.ShouldBe(nameof(PlanningRunStatus.NeedsClarification));
        PlanningClarificationResponse clarification = published.Clarification.ShouldNotBeNull();
        clarification.Summary.ShouldBe("A story about heartbreak.");
        clarification.Questions.ShouldBe(["Which system should be built?", "Who will use it?"]);
    }

    [Theory]
    [InlineData(LibraryReason.NotBuildable, DomainReason.NotBuildable)]
    [InlineData(LibraryReason.DifferentProducts, DomainReason.DifferentProducts)]
    [InlineData(LibraryReason.ConflictingDocuments, DomainReason.ConflictingDocuments)]
    public async Task The_reason_of_a_clarification_is_kept_on_the_run_and_published(LibraryReason given, DomainReason expected)
    {
        GivenUpdates(new ClarificationRequested("Summary.", ["Which one?", "Is one out of date?"]) { Reason = given });

        await RunAsync(PlanningJobKind.Start);

        _run.Clarification.ShouldNotBeNull().Reason.ShouldBe(expected);
        _published.Published.Last().Clarification.ShouldNotBeNull().Reason.ShouldBe(expected.ToString());
    }

    [Fact]
    public async Task A_clarification_without_questions_fails_the_run_instead_of_ending_it_quietly()
    {
        GivenUpdates(new ClarificationRequested("A story.", []));

        await RunAsync(PlanningJobKind.Start);

        _run.Status.ShouldBe(PlanningRunStatus.Failed);
        _run.Clarification.ShouldBeNull();
    }

    [Fact]
    public async Task The_scope_check_stage_and_its_inconclusive_warning_are_recorded_and_published()
    {
        GivenUpdates(
            new StageProgressed(PlanningStage.CheckingScope, AgentNames.IntakeChecker, 0, 1),
            new StepWarning(PlanningStage.CheckingScope, AgentNames.IntakeChecker, WarningCode.IntakeCheckInconclusive),
            new BlueprintAwaitingReview(PlanningUpdates.Blueprint));

        await RunAsync(PlanningJobKind.Start);

        _published.Published.First().Stage.ShouldBe(nameof(PlanningRunStage.CheckingScope));
        _run.Warnings.ShouldBe([new PlanningRunWarning(PlanningRunStage.CheckingScope, PlanningWarningCode.IntakeCheckInconclusive)]);
        _published.Published.First(run => run.Warnings.Count > 0).Warnings.Single().Message.ShouldBe("The scope check was inconclusive; planning continued.");
    }

    [Fact]
    public async Task The_new_stages_are_recorded_on_the_run()
    {
        GivenUpdates(
            new StageProgressed(PlanningStage.DecomposingTasks, "TaskDecomposer", 0, 1),
            new StageProgressed(PlanningStage.AllocatingCapacity, null, 0, 1));

        await RunAsync(PlanningJobKind.Start);

        _published.Published.Select(run => run.Stage).Take(2)
            .ShouldBe([nameof(PlanningRunStage.DecomposingTasks), nameof(PlanningRunStage.AllocatingCapacity)]);
    }

    [Fact]
    public async Task A_decision_job_hands_the_decision_to_the_workflow()
    {
        var decision = new BlueprintDecision([new ChoiceSwap("Backend", "Go", "Go", false)]);
        BlueprintDecision? seen = null;
        _workflow.ResumeWithBlueprintDecisionAsync(
                Arg.Any<ResumePlanning>(), Arg.Do<BlueprintDecision>(request => seen = request), Arg.Any<CancellationToken>())
            .Returns(PlanningUpdates.Stream([new PlanProposed(PlanningUpdates.Proposal)]));

        await RunAsync(PlanningJobKind.BlueprintDecision, decision);

        seen.ShouldBe(decision);
    }

    [Fact]
    public async Task A_decision_job_without_a_decision_fails_the_run()
    {
        await RunAsync(PlanningJobKind.BlueprintDecision);

        _run.Status.ShouldBe(PlanningRunStatus.Failed);
        _run.Failure.ShouldNotBeNull().Code.ShouldBe(nameof(FailureCode.Unexpected));
    }

    [Fact]
    public async Task A_retry_job_retries_the_failed_run_from_its_checkpoint()
    {
        _workflow.RetryFailedRunAsync(Arg.Any<ResumePlanning>(), Arg.Any<CancellationToken>())
            .Returns(PlanningUpdates.Stream([new BlueprintAwaitingReview(PlanningUpdates.Blueprint)]));

        await RunAsync(PlanningJobKind.Retry);

        _run.Status.ShouldBe(PlanningRunStatus.AwaitingBlueprintReview);
        _workflow.Received(1).RetryFailedRunAsync(
            new ResumePlanning(new LibraryRunId(_run.Id.Value), _run.MapParallelism), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_stages_after_the_analysis_change_the_stage_and_keep_the_chunk_counts()
    {
        GivenUpdates(
            PlanningUpdates.Progress(4, 4),
            new StageProgressed(PlanningStage.DesigningBlueprint, "SolutionArchitect", 0, 1));

        await RunAsync(PlanningJobKind.Start);

        _published.Published[1].Stage.ShouldBe(nameof(PlanningRunStage.DesigningBlueprint));
        _published.Published[1].ChunksAnalysed.ShouldBe(4);
    }

    [Fact]
    public async Task A_failure_the_workflow_reports_fails_the_run_and_keeps_its_checkpoints()
    {
        GivenUpdates(new RunFailed(PlanningStage.Analysing, FailureCode.LlmNotConfigured, "No model."));

        await RunAsync(PlanningJobKind.Start);

        _run.Status.ShouldBe(PlanningRunStatus.Failed);
        _run.Failure.ShouldBe(new PlanningFailure(nameof(FailureCode.LlmNotConfigured), "No model."));
        await _runs.DidNotReceiveWithAnyArgs().SaveFinishedRunAsync(default, TestContext.Current.CancellationToken);
        _published.Published.Last().Status.ShouldBe(nameof(PlanningRunStatus.Failed));
    }

    [Fact]
    public async Task A_failed_run_warns_with_the_failure_code_only_and_keeps_the_message_at_debug()
    {
        GivenUpdates(new RunFailed(PlanningStage.Analysing, FailureCode.LlmNotConfigured, "Quoted verifier text."));

        await RunAsync(PlanningJobKind.Start);

        _logger.Entries.Where(entry => entry.Level >= LogLevel.Information)
            .ShouldAllBe(entry => !entry.Message.Contains("Quoted verifier text.", StringComparison.Ordinal));
        _logger.Entries.ShouldContain(entry => entry.Level == LogLevel.Warning && entry.Message.Contains(nameof(FailureCode.LlmNotConfigured), StringComparison.Ordinal));
        _logger.Entries.ShouldContain(entry => entry.Level == LogLevel.Debug && entry.Message.Contains("Quoted verifier text.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task An_unexpected_exception_fails_the_run_with_a_user_message_and_logs_the_detail()
    {
        _workflow.StartAsync(Arg.Any<StartPlanning>(), Arg.Any<CancellationToken>())
            .Returns(PlanningUpdates.Stream([PlanningUpdates.Progress(1, 2)], new InvalidOperationException("secret detail")));

        Result result = await RunAsync(PlanningJobKind.Start);

        result.IsSuccess.ShouldBeTrue();
        _run.Status.ShouldBe(PlanningRunStatus.Failed);
        PlanningFailure failure = _run.Failure.ShouldNotBeNull();
        failure.Code.ShouldBe(nameof(FailureCode.Unexpected));
        failure.Message.ShouldNotContain("secret detail");
        _logger.Entries.ShouldContain(entry => entry.Level == LogLevel.Error);
    }

    [Fact]
    public async Task A_plan_that_cannot_be_saved_fails_the_run_as_it_was_stored()
    {
        PlanningRun stored = PlanningRunBuilder.Running(_project.Id);
        _runs.ReloadAsync(_run.Id, Arg.Any<CancellationToken>()).Returns(stored);
        _runs.SaveFinishedRunAsync(_run.Id, Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("connection lost"));
        GivenDecisionStream(new BlueprintApproved(PlanningUpdates.Blueprint), new PlanProposed(PlanningUpdates.Proposal));

        Result result = await RunAsync(PlanningJobKind.BlueprintDecision, new BlueprintDecision([]));

        result.IsSuccess.ShouldBeTrue();
        stored.Status.ShouldBe(PlanningRunStatus.Failed);
        stored.Failure.ShouldNotBeNull().Code.ShouldBe(nameof(FailureCode.Unexpected));
        _published.Published.Last().Status.ShouldBe(nameof(PlanningRunStatus.Failed));
    }

    [Fact]
    public async Task A_blueprint_pause_that_cannot_be_saved_fails_the_run_as_it_was_stored()
    {
        PlanningRun stored = PlanningRunBuilder.Running(_project.Id);
        _runs.ReloadAsync(_run.Id, Arg.Any<CancellationToken>()).Returns(stored);
        _runs.When(runs => runs.SaveChangesAsync(Arg.Any<CancellationToken>())).Do(_ =>
        {
            if (_run.Status == PlanningRunStatus.AwaitingBlueprintReview && stored.Status == PlanningRunStatus.Running)
            {
                throw new InvalidOperationException("connection lost");
            }
        });
        GivenUpdates(new BlueprintAwaitingReview(PlanningUpdates.Blueprint));

        await RunAsync(PlanningJobKind.Start);

        stored.Status.ShouldBe(PlanningRunStatus.Failed);
        _published.Published.Last().Status.ShouldBe(nameof(PlanningRunStatus.Failed));
    }

    [Fact]
    public async Task An_exception_after_the_result_was_saved_leaves_the_saved_run_as_it_is()
    {
        PlanningRun stored = PlanningRunBuilder.AwaitingReview(_project.Id);
        _runs.ReloadAsync(_run.Id, Arg.Any<CancellationToken>()).Returns(stored);
        _workflow.StartAsync(Arg.Any<StartPlanning>(), Arg.Any<CancellationToken>())
            .Returns(PlanningUpdates.Stream([PlanningUpdates.Progress(1, 2)], new InvalidOperationException("late")));

        Result result = await RunAsync(PlanningJobKind.Start);

        result.IsSuccess.ShouldBeTrue();
        stored.Status.ShouldBe(PlanningRunStatus.AwaitingBlueprintReview);
    }

    [Fact]
    public async Task An_exception_in_a_run_that_was_deleted_meanwhile_reports_the_run_as_not_found()
    {
        _runs.ReloadAsync(_run.Id, Arg.Any<CancellationToken>()).Returns((PlanningRun?)null);
        _workflow.StartAsync(Arg.Any<StartPlanning>(), Arg.Any<CancellationToken>())
            .Returns(PlanningUpdates.Stream([PlanningUpdates.Progress(1, 2)], new InvalidOperationException("gone")));

        Result result = await RunAsync(PlanningJobKind.Start);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotFound);
    }

    [Fact]
    public async Task A_stream_that_ends_without_a_blueprint_or_plan_fails_the_run()
    {
        GivenUpdates(PlanningUpdates.Progress(1, 2));

        await RunAsync(PlanningJobKind.Start);

        _run.Status.ShouldBe(PlanningRunStatus.Failed);
        _run.Failure.ShouldNotBeNull().Code.ShouldBe(nameof(FailureCode.Unexpected));
    }

    [Fact]
    public async Task A_resume_job_resumes_the_workflow_without_loading_the_project()
    {
        _workflow.ResumeAfterInterruptionAsync(Arg.Any<ResumePlanning>(), Arg.Any<CancellationToken>())
            .Returns(PlanningUpdates.Stream([new BlueprintAwaitingReview(PlanningUpdates.Blueprint)]));

        await RunAsync(PlanningJobKind.Resume);

        _run.Status.ShouldBe(PlanningRunStatus.AwaitingBlueprintReview);
        _workflow.Received(1).ResumeAfterInterruptionAsync(
            new ResumePlanning(new LibraryRunId(_run.Id.Value), _run.MapParallelism), Arg.Any<CancellationToken>());
        await _projects.DidNotReceiveWithAnyArgs().FindAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Cancellation_propagates_and_leaves_the_run_running()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        _workflow.StartAsync(Arg.Any<StartPlanning>(), Arg.Any<CancellationToken>())
            .Returns(PlanningUpdates.Stream([PlanningUpdates.Progress(1, 2)]));

        await Should.ThrowAsync<OperationCanceledException>(() =>
            _handler.HandleAsync(new RunPlanningJobCommand(_run.Id.Value, PlanningJobKind.Start), source.Token));

        _run.Status.ShouldBe(PlanningRunStatus.Running);
    }

    [Fact]
    public async Task A_run_that_is_not_running_is_not_run_again()
    {
        _run.AwaitBlueprintReview(ProjectBuilder.Now);

        Result result = await RunAsync(PlanningJobKind.Start);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.Conflict);
        _workflow.DidNotReceiveWithAnyArgs().StartAsync(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task An_unknown_run_is_not_found()
    {
        Result result = await _handler.HandleAsync(
            new RunPlanningJobCommand(Guid.NewGuid(), PlanningJobKind.Start), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotFound);
    }

    private static async IAsyncEnumerable<PlanningUpdate> StreamThatWritesACheckpointAfterTheBlueprint(List<string> events)
    {
        events.Add("blueprint reported");
        yield return new BlueprintAwaitingReview(PlanningUpdates.Blueprint);

        await Task.Yield();
        events.Add("last checkpoint written");
    }

    private static RiskFindings OverloadedFindings() => new(
        [], [new OverloadFinding("R1", new PlanForge.Agents.Abstractions.Matching.MemberId(Guid.NewGuid()), 95m, 100m)], [], []);

    private void GivenFindings() => _analyzer.Analyse(Arg.Any<RiskAnalysisRequest>()).Returns(OverloadedFindings());

    private void GivenRiskReview(RiskReviewResult result) =>
        _riskReviewer.ReviewAsync(Arg.Any<RiskReviewRequest>(), Arg.Any<IAgentTextSink?>(), Arg.Any<IExternalToolCallSink?>(), Arg.Any<CancellationToken>()).Returns(result);

    private void GivenDecisionStream(params PlanningUpdate[] updates) =>
        _workflow.ResumeWithBlueprintDecisionAsync(Arg.Any<ResumePlanning>(), Arg.Any<BlueprintDecision>(), Arg.Any<CancellationToken>())
            .Returns(PlanningUpdates.Stream(updates));

    private void GivenUpdates(params PlanningUpdate[] updates) =>
        _workflow.StartAsync(Arg.Any<StartPlanning>(), Arg.Any<CancellationToken>()).Returns(PlanningUpdates.Stream(updates));

    private Task<Result> RunAsync(PlanningJobKind kind, BlueprintDecision? decision = null) =>
        _handler.HandleAsync(new RunPlanningJobCommand(_run.Id.Value, kind, decision), TestContext.Current.CancellationToken);
}
