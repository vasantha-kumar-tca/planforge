using PlanForge.Domain.Documents;
using PlanForge.Domain.Results;
using PlanForge.Domain.Tests.TestData;

namespace PlanForge.Domain.Tests.Documents;

public sealed class RequirementsDocumentTests
{
    private const int MaxAttempts = 3;

    private static readonly DocumentStatus[] _allStatuses = Enum.GetValues<DocumentStatus>();

    private static readonly Dictionary<string, DocumentStatus[]> _statusesEachActionAllowsFrom = new()
    {
        ["BeginChecking"] = [DocumentStatus.Queued],
        ["BeginExtracting"] = [DocumentStatus.Checking],
        ["BeginChunking"] = [DocumentStatus.Extracting],
        ["Complete"] = [DocumentStatus.Chunking],
        ["Fail"] = [DocumentStatus.Queued, DocumentStatus.Checking, DocumentStatus.Extracting, DocumentStatus.Chunking],
        ["RecoverAfterRestart"] = [DocumentStatus.Queued, DocumentStatus.Checking, DocumentStatus.Extracting, DocumentStatus.Chunking],
    };

    /// <summary>Every action from every status, with whether the status machine allows it.</summary>
    public static TheoryData<string, DocumentStatus, bool> TransitionTable()
    {
        var table = new TheoryData<string, DocumentStatus, bool>();
        foreach ((string action, DocumentStatus[] allowedFrom) in _statusesEachActionAllowsFrom)
        {
            foreach (DocumentStatus status in _allStatuses)
            {
                table.Add(action, status, allowedFrom.Contains(status));
            }
        }

        return table;
    }

    [Fact]
    public void A_new_document_is_queued_with_owner_project_name_source_and_size()
    {
        RequirementsDocument document = DocumentBuilder.Queued();

        document.Id.Value.ShouldNotBe(Guid.Empty);
        document.OwnerId.ShouldBe(DocumentBuilder.Owner);
        document.ProjectId.ShouldBe(DocumentBuilder.Project);
        document.DisplayFileName.Value.ShouldBe("spec.md");
        document.Source.ShouldBe(DocumentSource.Uploaded);
        document.SizeBytes.ShouldBe(1_024);
        document.Status.ShouldBe(DocumentStatus.Queued);
        document.Format.ShouldBeNull();
        document.ProcessingAttempts.ShouldBe(0);
        document.ChunkCount.ShouldBeNull();
        document.Failure.ShouldBeNull();
        document.CreatedAt.ShouldBe(DocumentBuilder.Now);
        document.UpdatedAt.ShouldBe(DocumentBuilder.Now);
        document.IsFinished.ShouldBeFalse();
    }

    [Fact]
    public void A_document_without_an_owner_is_a_programmer_error()
    {
        Should.Throw<ArgumentException>(() => RequirementsDocument.Create(
            DocumentId.New(), default, DocumentBuilder.Project, DisplayFileName.Pasted, DocumentSource.Pasted, 10, DocumentBuilder.Now));
    }

    [Fact]
    public void A_negative_size_is_a_programmer_error()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => RequirementsDocument.Create(
            DocumentId.New(), DocumentBuilder.Owner, DocumentBuilder.Project, DisplayFileName.Pasted, DocumentSource.Pasted, -1, DocumentBuilder.Now));
    }

    [Fact]
    public void A_document_without_a_file_name_is_a_programmer_error()
    {
        Should.Throw<ArgumentNullException>(() => RequirementsDocument.Create(
            DocumentId.New(), DocumentBuilder.Owner, DocumentBuilder.Project, null!, DocumentSource.Pasted, 10, DocumentBuilder.Now));
    }

    [Fact]
    public void The_happy_path_runs_through_every_stage_to_ready()
    {
        RequirementsDocument document = DocumentBuilder.Queued();

        document.BeginChecking(DocumentBuilder.Now).IsSuccess.ShouldBeTrue();
        document.Status.ShouldBe(DocumentStatus.Checking);
        document.BeginExtracting(DocumentFormat.Markdown, DocumentBuilder.Now).IsSuccess.ShouldBeTrue();
        document.Status.ShouldBe(DocumentStatus.Extracting);
        document.BeginChunking(DocumentBuilder.Now).IsSuccess.ShouldBeTrue();
        document.Status.ShouldBe(DocumentStatus.Chunking);
        document.Complete(7, DocumentBuilder.Later).IsSuccess.ShouldBeTrue();

        document.Status.ShouldBe(DocumentStatus.Ready);
        document.ChunkCount.ShouldBe(7);
        document.Format.ShouldBe(DocumentFormat.Markdown);
        document.Failure.ShouldBeNull();
        document.UpdatedAt.ShouldBe(DocumentBuilder.Later);
        document.IsFinished.ShouldBeTrue();
    }

    [Theory]
    [MemberData(nameof(TransitionTable))]
    public void Each_action_is_allowed_only_from_the_statuses_of_the_status_machine(
        string action, DocumentStatus from, bool allowed)
    {
        RequirementsDocument document = DocumentBuilder.In(from);

        Result result = Apply(document, action);

        result.IsSuccess.ShouldBe(allowed);
        if (!allowed)
        {
            result.Errors.Count.ShouldBe(1);
            result.Errors[0].Code.ShouldBe("Documents.InvalidStatusChange");
            result.Errors[0].Type.ShouldBe(ErrorType.Conflict);
        }
    }

    [Theory]
    [MemberData(nameof(DisallowedTransitions))]
    public void A_refused_change_leaves_the_document_exactly_as_it_was(string action, DocumentStatus from)
    {
        RequirementsDocument document = DocumentBuilder.In(from);
        int attempts = document.ProcessingAttempts;
        DocumentFormat? format = document.Format;
        int? chunkCount = document.ChunkCount;
        DocumentFailure? failure = document.Failure;

        Apply(document, action).IsFailure.ShouldBeTrue();

        document.Status.ShouldBe(from);
        document.UpdatedAt.ShouldBe(DocumentBuilder.Now);
        document.ProcessingAttempts.ShouldBe(attempts);
        document.Format.ShouldBe(format);
        document.ChunkCount.ShouldBe(chunkCount);
        document.Failure.ShouldBe(failure);
    }

    public static TheoryData<string, DocumentStatus> DisallowedTransitions()
    {
        var table = new TheoryData<string, DocumentStatus>();
        foreach ((string action, DocumentStatus[] allowedFrom) in _statusesEachActionAllowsFrom)
        {
            foreach (DocumentStatus status in _allStatuses.Except(allowedFrom))
            {
                table.Add(action, status);
            }
        }

        return table;
    }

    [Fact]
    public void The_conflict_message_names_both_statuses()
    {
        RequirementsDocument document = DocumentBuilder.In(DocumentStatus.Ready);

        Result result = document.BeginChecking(DocumentBuilder.Later);

        result.Errors[0].Message.ShouldBe("A document that is Ready cannot become Checking.");
    }

    [Fact]
    public void Beginning_to_check_counts_one_attempt()
    {
        RequirementsDocument document = DocumentBuilder.Queued();

        document.BeginChecking(DocumentBuilder.Now);

        document.ProcessingAttempts.ShouldBe(1);
    }

    [Fact]
    public void A_refused_check_does_not_count_an_attempt()
    {
        RequirementsDocument document = DocumentBuilder.In(DocumentStatus.Extracting);
        int attempts = document.ProcessingAttempts;

        document.BeginChecking(DocumentBuilder.Later);

        document.ProcessingAttempts.ShouldBe(attempts);
    }

    [Fact]
    public void Beginning_to_extract_records_the_format()
    {
        RequirementsDocument document = DocumentBuilder.In(DocumentStatus.Checking);

        document.BeginExtracting(DocumentFormat.PlainText, DocumentBuilder.Later);

        document.Format.ShouldBe(DocumentFormat.PlainText);
    }

    [Fact]
    public void Completing_with_a_negative_count_is_a_programmer_error()
    {
        RequirementsDocument document = DocumentBuilder.In(DocumentStatus.Chunking);

        Should.Throw<ArgumentOutOfRangeException>(() => document.Complete(-1, DocumentBuilder.Later));
    }

    [Theory]
    [InlineData(DocumentStatus.Queued)]
    [InlineData(DocumentStatus.Checking)]
    [InlineData(DocumentStatus.Extracting)]
    [InlineData(DocumentStatus.Chunking)]
    public void Failing_keeps_the_reason_and_finishes_the_document(DocumentStatus from)
    {
        RequirementsDocument document = DocumentBuilder.In(from);

        Result result = document.Fail(DocumentErrors.NoText, DocumentBuilder.Later);

        result.IsSuccess.ShouldBeTrue();
        document.Status.ShouldBe(DocumentStatus.Failed);
        document.Failure.ShouldBe(new DocumentFailure("Documents.NoText", "The document contains no text."));
        document.UpdatedAt.ShouldBe(DocumentBuilder.Later);
        document.IsFinished.ShouldBeTrue();
    }

    [Fact]
    public void A_failed_document_cannot_fail_again_so_the_first_reason_stays()
    {
        RequirementsDocument document = DocumentBuilder.In(DocumentStatus.Failed);

        document.Fail(DocumentErrors.NoText, DocumentBuilder.Later).IsFailure.ShouldBeTrue();

        document.Failure.ShouldBe(new DocumentFailure("Documents.ProcessingError", DocumentErrors.ProcessingError.Message));
    }

    [Fact]
    public void Failing_without_a_reason_is_a_programmer_error()
    {
        RequirementsDocument document = DocumentBuilder.Queued();

        Should.Throw<ArgumentNullException>(() => document.Fail(null!, DocumentBuilder.Later));
    }

    [Theory]
    [InlineData(DocumentStatus.Checking)]
    [InlineData(DocumentStatus.Extracting)]
    [InlineData(DocumentStatus.Chunking)]
    public void Recovery_below_the_attempt_limit_queues_the_document_again(DocumentStatus interruptedAt)
    {
        RequirementsDocument document = DocumentBuilder.In(interruptedAt);

        Result result = document.RecoverAfterRestart(MaxAttempts, DocumentBuilder.Later);

        result.IsSuccess.ShouldBeTrue();
        document.Status.ShouldBe(DocumentStatus.Queued);
        document.Format.ShouldBeNull();
        document.Failure.ShouldBeNull();
        document.ProcessingAttempts.ShouldBe(1);
        document.UpdatedAt.ShouldBe(DocumentBuilder.Later);
    }

    [Fact]
    public void Recovery_of_a_document_that_never_started_leaves_it_queued_with_no_attempt()
    {
        RequirementsDocument document = DocumentBuilder.Queued();

        document.RecoverAfterRestart(MaxAttempts, DocumentBuilder.Later).IsSuccess.ShouldBeTrue();

        document.Status.ShouldBe(DocumentStatus.Queued);
        document.ProcessingAttempts.ShouldBe(0);
    }

    [Fact]
    public void Recovery_at_the_attempt_limit_fails_the_document_as_interrupted()
    {
        RequirementsDocument document = InterruptedTimes(MaxAttempts);

        Result result = document.RecoverAfterRestart(MaxAttempts, DocumentBuilder.Later);

        result.IsSuccess.ShouldBeTrue();
        document.Status.ShouldBe(DocumentStatus.Failed);
        document.Failure.ShouldBe(new DocumentFailure(
            "Documents.ProcessingInterrupted", "Processing was interrupted 3 times. Upload the document again."));
    }

    [Fact]
    public void Recovery_one_attempt_below_the_limit_still_queues_the_document()
    {
        RequirementsDocument document = InterruptedTimes(MaxAttempts - 1);

        document.RecoverAfterRestart(MaxAttempts, DocumentBuilder.Later);

        document.Status.ShouldBe(DocumentStatus.Queued);
        document.ProcessingAttempts.ShouldBe(MaxAttempts - 1);
    }

    [Fact]
    public void The_limit_is_the_one_passed_in_and_not_a_fixed_number()
    {
        RequirementsDocument document = InterruptedTimes(1);

        document.RecoverAfterRestart(1, DocumentBuilder.Later);

        document.Status.ShouldBe(DocumentStatus.Failed);
        document.Failure.ShouldBe(new DocumentFailure(
            "Documents.ProcessingInterrupted", "Processing was interrupted 1 times. Upload the document again."));
    }

    [Theory]
    [InlineData(DocumentStatus.Ready)]
    [InlineData(DocumentStatus.Failed)]
    public void A_finished_document_is_not_recovered_even_at_the_attempt_limit(DocumentStatus finished)
    {
        RequirementsDocument document = DocumentBuilder.In(finished);

        document.RecoverAfterRestart(1, DocumentBuilder.Later).IsFailure.ShouldBeTrue();

        document.Status.ShouldBe(finished);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Recovery_with_no_attempts_allowed_is_a_programmer_error(int maxAttempts)
    {
        RequirementsDocument document = DocumentBuilder.Queued();

        Should.Throw<ArgumentOutOfRangeException>(() => document.RecoverAfterRestart(maxAttempts, DocumentBuilder.Later));
    }

    // Starts the document `attempts` times, each time interrupted by a restart, then starts it once
    // more so it is unfinished (Checking) with `attempts` attempts counted.
    private static RequirementsDocument InterruptedTimes(int attempts)
    {
        RequirementsDocument document = DocumentBuilder.Queued();
        for (int attempt = 1; attempt < attempts; attempt++)
        {
            document.BeginChecking(DocumentBuilder.Now);
            document.RecoverAfterRestart(int.MaxValue, DocumentBuilder.Now);
        }

        document.BeginChecking(DocumentBuilder.Now);
        return document;
    }

    private static Result Apply(RequirementsDocument document, string action) => action switch
    {
        "BeginChecking" => document.BeginChecking(DocumentBuilder.Later),
        "BeginExtracting" => document.BeginExtracting(DocumentFormat.Markdown, DocumentBuilder.Later),
        "BeginChunking" => document.BeginChunking(DocumentBuilder.Later),
        "Complete" => document.Complete(1, DocumentBuilder.Later),
        "Fail" => document.Fail(DocumentErrors.ProcessingError, DocumentBuilder.Later),
        "RecoverAfterRestart" => document.RecoverAfterRestart(MaxAttempts, DocumentBuilder.Later),
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Unknown action in the transition table."),
    };
}
