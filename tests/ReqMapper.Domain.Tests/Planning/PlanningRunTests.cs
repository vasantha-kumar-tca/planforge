using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.Tests.Planning;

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
        run.Stage.ShouldBe(PlanningRunStage.Analysing);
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
        run.Complete(_later);

        Result result = run.RecordProgress(PlanningRunStage.Analysing, 1, 2, _later.AddMinutes(1));

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.Conflict);
        run.ChunksAnalysed.ShouldBe(0);
        run.UpdatedAt.ShouldBe(_later);
    }

    [Fact]
    public void A_running_run_completes()
    {
        PlanningRun run = Start();

        Result result = run.Complete(_later);

        result.IsSuccess.ShouldBeTrue();
        run.Status.ShouldBe(PlanningRunStatus.Completed);
        run.UpdatedAt.ShouldBe(_later);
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
    [InlineData(PlanningRunStatus.Completed)]
    [InlineData(PlanningRunStatus.Failed)]
    public void A_finished_run_cannot_complete_fail_or_resume(PlanningRunStatus status)
    {
        PlanningRun run = In(status);

        Result complete = run.Complete(_later);
        Result fail = run.Fail("Unexpected", "message", _later);
        Result resume = run.BeginResume(MaxResumeAttempts, _later);

        foreach (Result result in new[] { complete, fail, resume })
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

    private static PlanningRun Start(IReadOnlyList<DocumentId>? documents = null)
    {
        Result<PlanningRun> result = PlanningRun.Start(_owner, _project, documents ?? [DocumentId.New()], 4, 1, _now);
        return result.Value;
    }

    private static PlanningRun In(PlanningRunStatus status)
    {
        PlanningRun run = Start();
        if (status == PlanningRunStatus.Completed)
        {
            run.Complete(_now);
        }
        else if (status == PlanningRunStatus.Failed)
        {
            run.Fail("Unexpected", "message", _now);
        }

        return run;
    }
}
