using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.Documents;

/// <summary>
/// A requirements document of a project, and the record of its ingestion job (ADR 0026). The
/// aggregate root. Its chunks are separate (<see cref="DocumentChunk"/>). The status machine is
/// <c>Queued → Checking → Extracting → Chunking → Ready</c>, and any status that is not
/// <see cref="DocumentStatus.Ready"/> or <see cref="DocumentStatus.Failed"/> can become
/// <see cref="DocumentStatus.Failed"/>. A change the machine does not allow returns a
/// <see cref="ErrorType.Conflict"/> result and leaves the document as it was.
/// </summary>
public sealed class RequirementsDocument
{
    private static readonly DocumentStatus[] _unfinishedStatuses =
    [
        DocumentStatus.Queued,
        DocumentStatus.Checking,
        DocumentStatus.Extracting,
        DocumentStatus.Chunking,
    ];

    private RequirementsDocument(
        DocumentId id,
        UserId ownerId,
        ProjectId projectId,
        DisplayFileName displayFileName,
        DocumentSource source,
        long sizeBytes,
        DateTimeOffset now)
    {
        Id = id;
        OwnerId = ownerId;
        ProjectId = projectId;
        DisplayFileName = displayFileName;
        Source = source;
        SizeBytes = sizeBytes;
        Status = DocumentStatus.Queued;
        CreatedAt = now;
        UpdatedAt = now;
    }

    // EF Core cannot bind the constructor's time parameter to a column, so it needs this
    // constructor and then fills every property. The values are never read before that.
    private RequirementsDocument()
    {
        DisplayFileName = DisplayFileName.Pasted;
    }

    public DocumentId Id { get; }

    /// <summary>The owner. Set once at creation and never changed (ADR 0012).</summary>
    public UserId OwnerId { get; }

    public ProjectId ProjectId { get; }

    public DisplayFileName DisplayFileName { get; }

    public DocumentSource Source { get; }

    /// <summary>Known once an extractor has been chosen; empty before.</summary>
    public DocumentFormat? Format { get; private set; }

    public long SizeBytes { get; }

    public DocumentStatus Status { get; private set; }

    /// <summary>How often processing has started. Restarts count, so a document that crashes the host cannot loop forever.</summary>
    public int ProcessingAttempts { get; private set; }

    /// <summary>Set when the document is <see cref="DocumentStatus.Ready"/>.</summary>
    public int? ChunkCount { get; private set; }

    /// <summary>Set when the document is <see cref="DocumentStatus.Failed"/>.</summary>
    public DocumentFailure? Failure { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Ready or Failed: nothing more will happen to the document.</summary>
    public bool IsFinished => Status is DocumentStatus.Ready or DocumentStatus.Failed;

    /// <summary>A new document, <see cref="DocumentStatus.Queued"/>. The caller makes the ID first because it names the stored file.</summary>
    public static RequirementsDocument Create(
        DocumentId id,
        UserId ownerId,
        ProjectId projectId,
        DisplayFileName displayFileName,
        DocumentSource source,
        long sizeBytes,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(displayFileName);
        ArgumentOutOfRangeException.ThrowIfNegative(sizeBytes);
        if (ownerId == default)
        {
            throw new ArgumentException("A document needs an owner.", nameof(ownerId));
        }

        return new RequirementsDocument(id, ownerId, projectId, displayFileName, source, sizeBytes, now);
    }

    /// <summary>Queued to Checking. Counts one processing attempt.</summary>
    public Result BeginChecking(DateTimeOffset now)
    {
        Result moved = MoveTo(DocumentStatus.Checking, [DocumentStatus.Queued], now);
        if (moved.IsSuccess)
        {
            ProcessingAttempts++;
        }

        return moved;
    }

    /// <summary>Checking to Extracting, with the format the chosen extractor reads.</summary>
    public Result BeginExtracting(DocumentFormat format, DateTimeOffset now)
    {
        Result moved = MoveTo(DocumentStatus.Extracting, [DocumentStatus.Checking], now);
        if (moved.IsSuccess)
        {
            Format = format;
        }

        return moved;
    }

    /// <summary>Extracting to Chunking.</summary>
    public Result BeginChunking(DateTimeOffset now) =>
        MoveTo(DocumentStatus.Chunking, [DocumentStatus.Extracting], now);

    /// <summary>Chunking to Ready, with the number of chunks that were saved.</summary>
    public Result Complete(int chunkCount, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(chunkCount);

        Result moved = MoveTo(DocumentStatus.Ready, [DocumentStatus.Chunking], now);
        if (moved.IsSuccess)
        {
            ChunkCount = chunkCount;
        }

        return moved;
    }

    /// <summary>Any status that is not finished to Failed, keeping the reason.</summary>
    public Result Fail(ResultError reason, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(reason);

        Result moved = MoveTo(DocumentStatus.Failed, _unfinishedStatuses, now);
        if (moved.IsSuccess)
        {
            Failure = new DocumentFailure(reason.Code, reason.Message);
        }

        return moved;
    }

    /// <summary>
    /// After the host restarted while the document was unfinished: back to Queued so it runs again,
    /// or to Failed when it has already started <paramref name="maxProcessingAttempts"/> times.
    /// Whatever the earlier run produced is forgotten.
    /// </summary>
    public Result RecoverAfterRestart(int maxProcessingAttempts, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxProcessingAttempts, 0);

        if (ProcessingAttempts >= maxProcessingAttempts)
        {
            return Fail(DocumentErrors.ProcessingInterrupted(ProcessingAttempts), now);
        }

        Result moved = MoveTo(DocumentStatus.Queued, _unfinishedStatuses, now);
        if (moved.IsSuccess)
        {
            Format = null;
        }

        return moved;
    }

    private Result MoveTo(DocumentStatus next, DocumentStatus[] allowedFrom, DateTimeOffset now)
    {
        if (!allowedFrom.Contains(Status))
        {
            return Result.Failure(DocumentErrors.InvalidStatusChange(Status, next));
        }

        Status = next;
        UpdatedAt = now;
        return Result.Success();
    }
}
