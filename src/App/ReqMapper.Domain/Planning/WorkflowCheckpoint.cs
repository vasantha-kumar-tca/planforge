using ReqMapper.Domain.Ownership;

namespace ReqMapper.Domain.Planning;

/// <summary>
/// One saved checkpoint of a planning run: the workflow's state after a batch, so a restart can
/// continue from it. The payload is JSON text that only the workflow understands; the domain keeps
/// it as it is. The checkpoint carries its own owner (ADR 0012) so it can be filtered without a join.
/// </summary>
public sealed class WorkflowCheckpoint
{
    private WorkflowCheckpoint(
        UserId ownerId, PlanningRunId runId, string checkpointId, string? parentCheckpointId, string payload, DateTimeOffset createdAt)
    {
        OwnerId = ownerId;
        RunId = runId;
        CheckpointId = checkpointId;
        ParentCheckpointId = parentCheckpointId;
        Payload = payload;
        CreatedAt = createdAt;
    }

    // EF Core cannot bind every constructor parameter to a column, so it needs this constructor
    // and then fills every property. The values are never read before that.
    private WorkflowCheckpoint()
    {
        CheckpointId = string.Empty;
        Payload = string.Empty;
    }

    public UserId OwnerId { get; }

    public PlanningRunId RunId { get; }

    /// <summary>Unique within the run.</summary>
    public string CheckpointId { get; }

    public string? ParentCheckpointId { get; }

    /// <summary>The workflow state as JSON text.</summary>
    public string Payload { get; }

    public DateTimeOffset CreatedAt { get; }

    public static WorkflowCheckpoint Create(
        UserId ownerId, PlanningRunId runId, string checkpointId, string? parentCheckpointId, string payload, DateTimeOffset createdAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(checkpointId);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(checkpointId.Length, PlanningRunLimits.MaxCheckpointIdLength);
        ArgumentException.ThrowIfNullOrWhiteSpace(payload);
        if (parentCheckpointId is not null)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(parentCheckpointId.Length, PlanningRunLimits.MaxCheckpointIdLength);
        }

        if (ownerId == default)
        {
            throw new ArgumentException("A checkpoint needs an owner.", nameof(ownerId));
        }

        return new WorkflowCheckpoint(ownerId, runId, checkpointId, parentCheckpointId, payload, createdAt);
    }
}
