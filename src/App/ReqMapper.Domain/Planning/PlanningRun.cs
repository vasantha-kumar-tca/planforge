using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.Planning;

/// <summary>
/// One run of the planning workflow over a project's requirements documents, and the record the
/// host keeps of it (ADR 0026 applies the same idea to documents). The aggregate root. The status
/// machine is <c>Running → AwaitingBlueprintReview → Running → PlanReady</c>, and
/// <c>Running → Failed → Running</c> when the user retries, or <c>Running → NeedsClarification</c> when the documents do not describe something to build. <see cref="PlanningRunStatus.BlueprintApproved"/> and
/// <see cref="PlanningRunStatus.Completed"/> only exist on runs of earlier workflow versions; nothing leaves a
/// finished state. A change the machine does not allow returns a <see cref="ErrorType.Conflict"/> result and
/// leaves the run as it was.
/// </summary>
/// <remarks>
/// The run keeps the IDs of the documents that were ready when it started, so a document uploaded
/// later is not read by this run. The parallelism and the workflow's topology version are kept too,
/// because a restart must rebuild the same workflow to resume from its checkpoint.
/// </remarks>
public sealed class PlanningRun
{
    private readonly List<PlanningRunWarning> _warnings = [];

    private PlanningRun(
        PlanningRunId id,
        UserId ownerId,
        ProjectId projectId,
        IReadOnlyList<DocumentId> documentIds,
        int mapParallelism,
        int topologyVersion,
        PlanningScope scope,
        DateTimeOffset now)
    {
        Id = id;
        OwnerId = ownerId;
        ProjectId = projectId;
        DocumentIds = documentIds;
        MapParallelism = mapParallelism;
        TopologyVersion = topologyVersion;
        Scope = scope;
        Status = PlanningRunStatus.Running;
        Stage = PlanningRunStage.CheckingScope;
        CreatedAt = now;
        UpdatedAt = now;
    }

    // EF Core cannot bind the constructor's time parameter to a column, so it needs this
    // constructor and then fills every property. The values are never read before that.
    private PlanningRun()
    {
        DocumentIds = [];
        Scope = PlanningScope.EntirePool;
    }

    public PlanningRunId Id { get; }

    /// <summary>The owner. Set once at creation and never changed (ADR 0012).</summary>
    public UserId OwnerId { get; }

    public ProjectId ProjectId { get; }

    /// <summary>The documents the run reads, in the order it reads them. Fixed when the run starts.</summary>
    public IReadOnlyList<DocumentId> DocumentIds { get; }

    /// <summary>Who the run plans for. Fixed when the run starts; plan versions show it (ADR 0060).</summary>
    public PlanningScope Scope { get; }

    public PlanningRunStatus Status { get; private set; }

    public PlanningRunStage Stage { get; private set; }

    /// <summary>How many chunks the Requirements Analyst reads at the same time.</summary>
    public int MapParallelism { get; }

    /// <summary>The version of the workflow's shape this run started on. A checkpoint resumes only on the same version.</summary>
    public int TopologyVersion { get; }

    public int ChunksAnalysed { get; private set; }

    /// <summary>Zero until the workflow has counted the chunks.</summary>
    public int ChunkTotal { get; private set; }

    /// <summary>How often the run was resumed after a restart.</summary>
    public int ResumeAttempts { get; private set; }

    /// <summary>Set when the run is <see cref="PlanningRunStatus.Failed"/>.</summary>
    public PlanningFailure? Failure { get; private set; }

    /// <summary>Limitations of steps that still finished, such as external tools that were unavailable. Kept across a retry.</summary>
    public IReadOnlyList<PlanningRunWarning> Warnings => _warnings;

    /// <summary>Set when the run is <see cref="PlanningRunStatus.NeedsClarification"/>: what the documents ask for and what the user should say.</summary>
    public PlanningClarification? Clarification { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>A new run, <see cref="PlanningRunStatus.Running"/>. Fails when there is no document to read. No scope means the entire pool.</summary>
    public static Result<PlanningRun> Start(
        UserId ownerId,
        ProjectId projectId,
        IReadOnlyList<DocumentId> documentIds,
        int mapParallelism,
        int topologyVersion,
        DateTimeOffset now,
        PlanningScope? scope = null)
    {
        ArgumentNullException.ThrowIfNull(documentIds);
        ArgumentOutOfRangeException.ThrowIfLessThan(mapParallelism, 1);
        if (ownerId == default)
        {
            throw new ArgumentException("A planning run needs an owner.", nameof(ownerId));
        }

        if (documentIds.Count == 0)
        {
            return Result.Failure<PlanningRun>(PlanningRunErrors.NoReadyDocuments);
        }

        return Result.Success(new PlanningRun(
            PlanningRunId.New(), ownerId, projectId, [.. documentIds], mapParallelism, topologyVersion, scope ?? PlanningScope.EntirePool, now));
    }

    /// <summary>Records how far the workflow is. Only a running run has progress.</summary>
    public Result RecordProgress(PlanningRunStage stage, int chunksAnalysed, int chunkTotal, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(chunksAnalysed);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(chunksAnalysed, chunkTotal);

        if (Status != PlanningRunStatus.Running)
        {
            return Result.Failure(PlanningRunErrors.InvalidStatusChange(Status, PlanningRunStatus.Running));
        }

        Stage = stage;
        ChunksAnalysed = chunksAnalysed;
        ChunkTotal = chunkTotal;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>Moves a running run to another stage without changing its chunk counts.</summary>
    public Result EnterStage(PlanningRunStage stage, DateTimeOffset now)
    {
        if (Status != PlanningRunStatus.Running)
        {
            return Result.Failure(PlanningRunErrors.InvalidStatusChange(Status, PlanningRunStatus.Running));
        }

        Stage = stage;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>
    /// Notes that a step ran with a limitation. Recording the same stage and code again changes nothing. Only a running
    /// run has warnings added.
    /// </summary>
    public Result RecordWarning(PlanningRunStage stage, PlanningWarningCode code, DateTimeOffset now)
    {
        if (Status != PlanningRunStatus.Running)
        {
            return Result.Failure(PlanningRunErrors.InvalidStatusChange(Status, PlanningRunStatus.Running));
        }

        PlanningRunWarning warning = new(stage, code);
        if (!_warnings.Contains(warning))
        {
            _warnings.Add(warning);
            UpdatedAt = now;
        }

        return Result.Success();
    }

    /// <summary>Running to AwaitingBlueprintReview: the blueprint is proposed and the run pauses for the user.</summary>
    public Result AwaitBlueprintReview(DateTimeOffset now) => MoveTo(PlanningRunStatus.AwaitingBlueprintReview, now);

    /// <summary>
    /// AwaitingBlueprintReview to Running, in the stage that applies the user's decision. Fails when the run
    /// is not waiting for a decision.
    /// </summary>
    public Result ResumeAfterReview(DateTimeOffset now)
    {
        if (Status != PlanningRunStatus.AwaitingBlueprintReview)
        {
            return Result.Failure(PlanningRunErrors.RunNotAwaitingReview);
        }

        Status = PlanningRunStatus.Running;
        Stage = PlanningRunStage.ApplyingDecision;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>Running to NeedsClarification: the documents do not describe something to build, so the run ends with questions.</summary>
    public Result RequestClarification(PlanningClarification clarification, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(clarification);

        Result moved = MoveTo(PlanningRunStatus.NeedsClarification, now);
        if (moved.IsSuccess)
        {
            Clarification = clarification;
        }

        return moved;
    }

    /// <summary>Running to PlanReady: the plan is allocated and saved as version 1.</summary>
    public Result CompletePlan(DateTimeOffset now) => MoveTo(PlanningRunStatus.PlanReady, now);

    /// <summary>
    /// Whether the user may retry this failed run: the workflow has not changed shape since the run started,
    /// the failure is not "checkpoint not resumable", and there is a checkpoint to continue from. A decision that
    /// the blueprint rejected is not retried either: the checkpoint still holds the same decision, so a retry
    /// could only fail the same way.
    /// </summary>
    public bool CanRetry(int currentTopologyVersion, bool hasCheckpoint) =>
        Status == PlanningRunStatus.Failed
        && Failure is { Code: not PlanningRunErrors.CheckpointNotResumableCode }
        && !(Stage == PlanningRunStage.ApplyingDecision && Failure.Code == PlanningRunErrors.BlueprintInvalidCode)
        && TopologyVersion == currentTopologyVersion
        && hasCheckpoint;

    /// <summary>Failed to Running for a retry by the user. The resume counter starts again, because the user chose this attempt.</summary>
    public Result BeginRetry(DateTimeOffset now)
    {
        if (Status != PlanningRunStatus.Failed)
        {
            return Result.Failure(PlanningRunErrors.RunNotFailed);
        }

        Status = PlanningRunStatus.Running;
        Failure = null;
        ResumeAttempts = 0;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>Running to Failed, keeping the reason. A message longer than the limit is cut.</summary>
    public Result Fail(string code, string message, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(code.Length, PlanningRunLimits.MaxFailureCodeLength);

        Result moved = MoveTo(PlanningRunStatus.Failed, now);
        if (moved.IsSuccess)
        {
            string kept = message.Length <= PlanningRunLimits.MaxFailureMessageLength
                ? message
                : message[..PlanningRunLimits.MaxFailureMessageLength];
            Failure = new PlanningFailure(code, kept);
        }

        return moved;
    }

    /// <summary>
    /// After the host restarted while the run was running: counts one more resume attempt, or marks
    /// the run Failed when it has already been resumed <paramref name="maxResumeAttempts"/> times.
    /// A successful result with <see cref="Status"/> still Running means "resume it".
    /// </summary>
    public Result BeginResume(int maxResumeAttempts, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxResumeAttempts, 0);

        if (Status != PlanningRunStatus.Running)
        {
            return Result.Failure(PlanningRunErrors.InvalidStatusChange(Status, PlanningRunStatus.Running));
        }

        if (ResumeAttempts >= maxResumeAttempts)
        {
            ResultError reason = PlanningRunErrors.ResumeLimitReached(ResumeAttempts);
            return Fail(reason.Code, reason.Message, now);
        }

        ResumeAttempts++;
        UpdatedAt = now;
        return Result.Success();
    }

    private Result MoveTo(PlanningRunStatus next, DateTimeOffset now)
    {
        if (Status != PlanningRunStatus.Running)
        {
            return Result.Failure(PlanningRunErrors.InvalidStatusChange(Status, next));
        }

        Status = next;
        UpdatedAt = now;
        return Result.Success();
    }
}
