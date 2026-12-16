using PlanForge.Domain.Documents;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Results;

namespace PlanForge.Domain.Tests.Planning;

public sealed class PlanningRunTests
{
    private const int MaxResumeAttempts = 2;

    private static readonly DateTimeOffset _now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _later = _now.AddMinutes(5);
    private static readonly UserId _owner = new(Guid.Parse("8b0f8f5e-2c4a-4f53-9d3e-6a1d2b7c9e01"));
    private static readonly ProjectId _project = ProjectId.New();

    [Fact]
    public void A_new_run_is_running_and_keeps_the_documents_in_order()
    {
        DocumentId[] documents = [DocumentId.New(), DocumentId.New()];

        PlanningRun run = Start(documents);

        run.Id.Value.ShouldNotBe(Guid.Empty);
        run.OwnerId.ShouldBe(_owner);
        run.ProjectId.ShouldBe(_project);
        run.DocumentIds.ShouldBe(documents);
        run.Status.ShouldBe(PlanningRunStatus.Running);
        run.Stage.ShouldBe(PlanningRunStage.CheckingScope);
        run.MapParallelism.ShouldBe(4);
        run.TopologyVersion.ShouldBe(1);
        run.ChunksAnalysed.ShouldBe(0);
        run.ChunkTotal.ShouldBe(0);
        run.ResumeAttempts.ShouldBe(0);
        run.Failure.ShouldBeNull();
        run.CreatedAt.ShouldBe(_now);
        run.UpdatedAt.ShouldBe(_now);
    }

    [Fact]
    public void The_document_snapshot_does_not_change_when_the_caller_changes_its_list()
    {
        DocumentId first = DocumentId.New();
        List<DocumentId> source = [first];

        PlanningRun run = Start(source);
        source.Add(DocumentId.New());

        run.DocumentIds.ShouldBe([first]);
    }

    [Fact]
    public void A_run_started_without_a_scope_plans_for_the_entire_pool()
    {
        Start().Scope.ShouldBe(PlanningScope.EntirePool);
    }

    [Fact]
    public void A_run_keeps_the_scope_it_started_with()
    {
        PlanningScope scope = PlanningScope.ForTeams([TeamId.New()], ["Payments"], [MemberId.New()]).Value;

        PlanningRun run = PlanningRun.Start(_owner, _project, [DocumentId.New()], 4, 1, _now, scope).Value;

        run.Scope.ShouldBe(scope);
    }

    [Fact]
    public void A_run_without_documents_is_refused()
    {
        Result<PlanningRun> result = PlanningRun.Start(_owner, _project, [], 4, 1, _now);

        result.IsFailure.ShouldBeTrue();
        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.NoReadyDocuments);
    }

    [Fact]
    public void A_run_without_an_owner_is_a_programmer_error()
    {
        Should.Throw<ArgumentException>(() => PlanningRun.Start(default, _project, [DocumentId.New()], 4, 1, _now));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_parallelism_below_one_is_a_programmer_error(int parallelism)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => PlanningRun.Start(_owner, _project, [DocumentId.New()], parallelism, 1, _now));
    }

    [Fact]
    public void Progress_is_recorded_while_running()
    {
        PlanningRun run = Start();

        Result result = run.RecordProgress(PlanningRunStage.Analysing, 3, 10, _later);

        result.IsSuccess.ShouldBeTrue();
        run.ChunksAnalysed.ShouldBe(3);
        run.ChunkTotal.ShouldBe(10);
        run.UpdatedAt.ShouldBe(_later);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(10, 10)]
    public void Progress_accepts_the_boundaries(int analysed, int total)
    {
        PlanningRun run = Start();

        run.RecordProgress(PlanningRunStage.Analysing, analysed, total, _later).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Progress_beyond_the_total_or_below_zero_is_a_programmer_error()
    {
        PlanningRun run = Start();

        Should.Throw<ArgumentOutOfRangeException>(() => run.RecordProgress(PlanningRunStage.Analysing, 11, 10, _later));
        Should.Throw<ArgumentOutOfRangeException>(() => run.RecordProgress(PlanningRunStage.Analysing, -1, 10, _later));
    }

    [Fact]
    public void Progress_of_a_finished_run_is_a_conflict_and_changes_nothing()
    {
        PlanningRun run = Start();
        run.CompletePlan(_later);

        Result result = run.RecordProgress(PlanningRunStage.Analysing, 1, 2, _later.AddMinutes(1));

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.Conflict);
        run.ChunksAnalysed.ShouldBe(0);
        run.UpdatedAt.ShouldBe(_later);
    }

    [Fact]
    public void A_running_run_pauses_for_the_blueprint_review()
    {
        PlanningRun run = Start();

        Result result = run.AwaitBlueprintReview(_later);

        result.IsSuccess.ShouldBeTrue();
        run.Status.ShouldBe(PlanningRunStatus.AwaitingBlueprintReview);
        run.UpdatedAt.ShouldBe(_later);
    }

    [Fact]
    public void A_run_that_waits_for_the_review_resumes_in_the_stage_that_applies_the_decision()
    {
        PlanningRun run = In(PlanningRunStatus.AwaitingBlueprintReview);

        Result result = run.ResumeAfterReview(_later);

        result.IsSuccess.ShouldBeTrue();
        run.Status.ShouldBe(PlanningRunStatus.Running);
        run.Stage.ShouldBe(PlanningRunStage.ApplyingDecision);
        run.UpdatedAt.ShouldBe(_later);
    }

    [Theory]
    [InlineData(PlanningRunStatus.Running)]
    [InlineData(PlanningRunStatus.PlanReady)]
    [InlineData(PlanningRunStatus.Failed)]
    public void Only_a_run_that_waits_for_the_review_resumes_after_it(PlanningRunStatus status)
    {
        PlanningRun run = In(status);

        Result result = run.ResumeAfterReview(_later);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotAwaitingReview);
        run.Status.ShouldBe(status);
    }

    [Fact]
    public void A_running_run_completes_its_plan()
    {
        PlanningRun run = Start();

        Result result = run.CompletePlan(_later);

        result.IsSuccess.ShouldBeTrue();
        run.Status.ShouldBe(PlanningRunStatus.PlanReady);
        run.UpdatedAt.ShouldBe(_later);
    }

    [Fact]
    public void A_running_run_can_enter_the_risk_review_stage_after_allocating_capacity()
    {
        PlanningRun run = Start();

        Result result = run.EnterStage(PlanningRunStage.ReviewingRisks, _later);

        result.IsSuccess.ShouldBeTrue();
        run.Stage.ShouldBe(PlanningRunStage.ReviewingRisks);
        ((int)PlanningRunStage.ReviewingRisks).ShouldBeGreaterThan((int)PlanningRunStage.AllocatingCapacity);
    }

    [Fact]
    public void Entering_a_stage_keeps_the_chunk_counts()
    {
        PlanningRun run = Start();
        run.RecordProgress(PlanningRunStage.Analysing, 4, 4, _later);

        Result result = run.EnterStage(PlanningRunStage.DesigningBlueprint, _later.AddMinutes(1));

        result.IsSuccess.ShouldBeTrue();
        run.Stage.ShouldBe(PlanningRunStage.DesigningBlueprint);
        run.ChunksAnalysed.ShouldBe(4);
        run.ChunkTotal.ShouldBe(4);
    }

    [Fact]
    public void A_run_that_is_not_running_does_not_enter_a_stage()
    {
        PlanningRun run = In(PlanningRunStatus.Failed);

        Result result = run.EnterStage(PlanningRunStage.DesigningBlueprint, _later);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.Conflict);
        run.Stage.ShouldBe(PlanningRunStage.CheckingScope);
    }

    [Fact]
    public void A_running_run_fails_with_its_reason()
    {
        PlanningRun run = Start();

        Result result = run.Fail("ChunksNotAnalysed", "2 of 9 chunks could not be analysed.", _later);

        result.IsSuccess.ShouldBeTrue();
        run.Status.ShouldBe(PlanningRunStatus.Failed);
        run.Failure.ShouldBe(new PlanningFailure("ChunksNotAnalysed", "2 of 9 chunks could not be analysed."));
    }

    [Fact]
    public void A_failure_message_at_the_limit_is_kept_and_a_longer_one_is_cut()
    {
        PlanningRun atLimit = Start();
        PlanningRun beyondLimit = Start();

        atLimit.Fail("Unexpected", new string('a', PlanningRunLimits.MaxFailureMessageLength), _later);
        beyondLimit.Fail("Unexpected", new string('a', PlanningRunLimits.MaxFailureMessageLength + 1), _later);

        atLimit.Failure!.Message.Length.ShouldBe(PlanningRunLimits.MaxFailureMessageLength);
        beyondLimit.Failure!.Message.Length.ShouldBe(PlanningRunLimits.MaxFailureMessageLength);
    }

    [Fact]
    public void A_failure_needs_a_code_and_a_message_of_allowed_size()
    {
        PlanningRun run = Start();

        Should.Throw<ArgumentException>(() => run.Fail(" ", "message", _later));
        Should.Throw<ArgumentException>(() => run.Fail("Code", "", _later));
        Should.Throw<ArgumentOutOfRangeException>(() =>
            run.Fail(new string('c', PlanningRunLimits.MaxFailureCodeLength + 1), "message", _later));
    }

    [Theory]
    [InlineData(PlanningRunStatus.AwaitingBlueprintReview)]
    [InlineData(PlanningRunStatus.PlanReady)]
    [InlineData(PlanningRunStatus.Failed)]
    public void A_run_that_is_not_running_cannot_pause_complete_fail_or_resume(PlanningRunStatus status)
    {
        PlanningRun run = In(status);

        Result pause = run.AwaitBlueprintReview(_later);
        Result complete = run.CompletePlan(_later);
        Result fail = run.Fail("Unexpected", "message", _later);
        Result resume = run.BeginResume(MaxResumeAttempts, _later);

        foreach (Result result in new[] { pause, complete, fail, resume })
        {
            result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.Conflict);
        }

        run.Status.ShouldBe(status);
        run.ResumeAttempts.ShouldBe(0);
    }

    [Fact]
    public void Resuming_counts_an_attempt_and_keeps_the_run_running()
    {
        PlanningRun run = Start();

        Result result = run.BeginResume(MaxResumeAttempts, _later);

        result.IsSuccess.ShouldBeTrue();
        run.Status.ShouldBe(PlanningRunStatus.Running);
        run.ResumeAttempts.ShouldBe(1);
        run.UpdatedAt.ShouldBe(_later);
    }

    [Fact]
    public void The_last_allowed_attempt_still_resumes_and_the_next_one_fails_the_run()
    {
        PlanningRun run = Start();

        run.BeginResume(MaxResumeAttempts, _later);
        run.BeginResume(MaxResumeAttempts, _later);
        run.Status.ShouldBe(PlanningRunStatus.Running);
        run.ResumeAttempts.ShouldBe(MaxResumeAttempts);

        Result result = run.BeginResume(MaxResumeAttempts, _later);

        result.IsSuccess.ShouldBeTrue();
        run.Status.ShouldBe(PlanningRunStatus.Failed);
        run.Failure.ShouldNotBeNull().Code.ShouldBe(PlanningRunErrors.ResumeLimitReachedCode);
        run.ResumeAttempts.ShouldBe(MaxResumeAttempts);
    }

    [Fact]
    public void A_maximum_below_one_is_a_programmer_error()
    {
        PlanningRun run = Start();

        Should.Throw<ArgumentOutOfRangeException>(() => run.BeginResume(0, _later));
    }

    [Fact]
    public void A_failed_run_with_a_checkpoint_on_the_same_topology_can_be_retried()
    {
        PlanningRun run = In(PlanningRunStatus.Failed);

        run.CanRetry(currentTopologyVersion: 1, hasCheckpoint: true).ShouldBeTrue();
    }

    [Fact]
    public void A_retry_is_not_offered_without_a_checkpoint_or_on_another_topology()
    {
        PlanningRun run = In(PlanningRunStatus.Failed);

        run.CanRetry(1, hasCheckpoint: false).ShouldBeFalse();
        run.CanRetry(2, hasCheckpoint: true).ShouldBeFalse();
    }

    [Fact]
    public void A_retry_is_not_offered_after_a_checkpoint_not_resumable_failure()
    {
        PlanningRun run = Start();
        run.Fail(PlanningRunErrors.CheckpointNotResumableCode, "message", _later);

        run.CanRetry(1, hasCheckpoint: true).ShouldBeFalse();
    }

    [Fact]
    public void A_retry_is_not_offered_after_the_blueprint_rejected_the_decision()
    {
        PlanningRun run = Start();
        run.AwaitBlueprintReview(_now);
        run.ResumeAfterReview(_now);
        run.Fail(PlanningRunErrors.BlueprintInvalidCode, "message", _later);

        run.CanRetry(1, hasCheckpoint: true).ShouldBeFalse();
    }

    [Fact]
    public void A_retry_is_offered_after_a_blueprint_invalid_failure_outside_the_decision_stage()
    {
        PlanningRun run = Start();
        run.Fail(PlanningRunErrors.BlueprintInvalidCode, "message", _later);

        run.CanRetry(1, hasCheckpoint: true).ShouldBeTrue();
    }

    [Theory]
    [InlineData(PlanningRunStatus.Running)]
    [InlineData(PlanningRunStatus.AwaitingBlueprintReview)]
    [InlineData(PlanningRunStatus.PlanReady)]
    public void A_retry_is_offered_only_for_a_failed_run(PlanningRunStatus status)
    {
        PlanningRun run = In(status);

        run.CanRetry(1, hasCheckpoint: true).ShouldBeFalse();
    }

    [Fact]
    public void A_retry_makes_the_failed_run_running_again_and_clears_the_failure_and_attempts()
    {
        PlanningRun run = Start();
        run.BeginResume(MaxResumeAttempts, _now);
        run.Fail("ChunksNotAnalysed", "message", _now);

        Result result = run.BeginRetry(_later);

        result.IsSuccess.ShouldBeTrue();
        run.Status.ShouldBe(PlanningRunStatus.Running);
        run.Failure.ShouldBeNull();
        run.ResumeAttempts.ShouldBe(0);
        run.UpdatedAt.ShouldBe(_later);
    }

    [Fact]
    public void Only_a_failed_run_is_retried()
    {
        PlanningRun run = Start();

        Result result = run.BeginRetry(_later);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotFailed);
        run.Status.ShouldBe(PlanningRunStatus.Running);
    }

    [Fact]
    public void A_new_run_has_no_warnings()
    {
        Start().Warnings.ShouldBeEmpty();
    }

    [Fact]
    public void A_warning_is_kept_and_moves_the_update_time()
    {
        PlanningRun run = Start();

        Result result = run.RecordWarning(PlanningRunStage.DesigningBlueprint, PlanningWarningCode.ExternalToolsUnavailable, _later);

        result.IsSuccess.ShouldBeTrue();
        run.Warnings.ShouldHaveSingleItem().ShouldBe(new PlanningRunWarning(PlanningRunStage.DesigningBlueprint, PlanningWarningCode.ExternalToolsUnavailable));
        run.UpdatedAt.ShouldBe(_later);
    }

    [Fact]
    public void The_same_warning_twice_is_kept_once_and_changes_nothing_the_second_time()
    {
        PlanningRun run = Start();
        run.RecordWarning(PlanningRunStage.DesigningBlueprint, PlanningWarningCode.ExternalToolsUnavailable, _later);

        Result again = run.RecordWarning(PlanningRunStage.DesigningBlueprint, PlanningWarningCode.ExternalToolsUnavailable, _later.AddHours(1));

        again.IsSuccess.ShouldBeTrue();
        run.Warnings.Count.ShouldBe(1);
        run.UpdatedAt.ShouldBe(_later);
    }

    [Fact]
    public void The_same_code_in_another_stage_is_a_second_warning()
    {
        PlanningRun run = Start();

        run.RecordWarning(PlanningRunStage.DesigningBlueprint, PlanningWarningCode.ExternalToolsUnavailable, _now);
        run.RecordWarning(PlanningRunStage.ReviewingRisks, PlanningWarningCode.ExternalToolsUnavailable, _now);

        run.Warnings.Select(warning => warning.Stage).ShouldBe([PlanningRunStage.DesigningBlueprint, PlanningRunStage.ReviewingRisks]);
    }

    [Theory]
    [InlineData(PlanningRunStatus.AwaitingBlueprintReview)]
    [InlineData(PlanningRunStatus.PlanReady)]
    [InlineData(PlanningRunStatus.Failed)]
    public void A_run_that_is_not_running_takes_no_warning(PlanningRunStatus status)
    {
        PlanningRun run = In(status);

        Result result = run.RecordWarning(PlanningRunStage.DesigningBlueprint, PlanningWarningCode.ExternalToolsUnavailable, _later);

        result.IsFailure.ShouldBeTrue();
        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.Conflict);
        run.Warnings.ShouldBeEmpty();
    }

    [Fact]
    public void Warnings_are_kept_when_a_failed_run_is_retried()
    {
        PlanningRun run = Start();
        run.RecordWarning(PlanningRunStage.DesigningBlueprint, PlanningWarningCode.ExternalToolsUnavailable, _now);
        run.Fail("Unexpected", "message", _now);

        run.BeginRetry(_later);

        run.Warnings.ShouldHaveSingleItem();
    }

    [Fact]
    public void A_running_run_ends_as_needing_clarification_with_the_questions()
    {
        PlanningRun run = Start();
        PlanningClarification clarification = Clarification();

        Result result = run.RequestClarification(clarification, _later);

        result.IsSuccess.ShouldBeTrue();
        run.Status.ShouldBe(PlanningRunStatus.NeedsClarification);
        run.Clarification.ShouldBe(clarification);
        run.UpdatedAt.ShouldBe(_later);
        run.Failure.ShouldBeNull();
    }

    [Theory]
    [InlineData(PlanningRunStatus.AwaitingBlueprintReview)]
    [InlineData(PlanningRunStatus.PlanReady)]
    [InlineData(PlanningRunStatus.Failed)]
    [InlineData(PlanningRunStatus.NeedsClarification)]
    public void A_run_that_is_not_running_does_not_request_clarification(PlanningRunStatus status)
    {
        PlanningRun run = In(status);
        PlanningClarification? before = run.Clarification;

        Result result = run.RequestClarification(Clarification(), _later);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.Conflict);
        run.Status.ShouldBe(status);
        run.Clarification.ShouldBe(before);
    }

    [Fact]
    public void A_run_needing_clarification_is_terminal_and_cannot_be_retried()
    {
        PlanningRun run = In(PlanningRunStatus.NeedsClarification);

        run.CanRetry(1, hasCheckpoint: true).ShouldBeFalse();
        run.BeginRetry(_later).Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.Conflict);
        run.RecordProgress(PlanningRunStage.Analysing, 0, 1, _later).IsFailure.ShouldBeTrue();
        run.AwaitBlueprintReview(_later).IsFailure.ShouldBeTrue();
        run.CompletePlan(_later).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void A_missing_clarification_is_a_programmer_error()
    {
        Should.Throw<ArgumentNullException>(() => Start().RequestClarification(null!, _later));
    }

    private static PlanningClarification Clarification() =>
        PlanningClarification.Create(ClarificationReason.NotBuildable, "A novel on heartbreak.", ["What should the system do?", "Who uses it?"]).Value;

    private static PlanningRun Start(IReadOnlyList<DocumentId>? documents = null)
    {
        Result<PlanningRun> result = PlanningRun.Start(_owner, _project, documents ?? [DocumentId.New()], 4, 1, _now);
        return result.Value;
    }

    private static PlanningRun In(PlanningRunStatus status)
    {
        PlanningRun run = Start();
        if (status == PlanningRunStatus.AwaitingBlueprintReview)
        {
            run.AwaitBlueprintReview(_now);
        }
        else if (status == PlanningRunStatus.PlanReady)
        {
            run.CompletePlan(_now);
        }
        else if (status == PlanningRunStatus.Failed)
        {
            run.Fail("Unexpected", "message", _now);
        }
        else if (status == PlanningRunStatus.NeedsClarification)
        {
            run.RequestClarification(Clarification(), _now);
        }

        return run;
    }
}
