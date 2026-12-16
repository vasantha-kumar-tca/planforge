using System.Text.Json;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Agents.AI.Workflows.Checkpointing;
using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Workflow;

/// <summary>
/// The workflow framework's checkpoint store, on top of the host's <see cref="IPlanningCheckpointStore"/>.
/// The framework's session ID is the run ID. The host keeps only the newest checkpoint, so the index has at most one entry.
/// </summary>
/// <remarks>
/// The framework's store methods take no cancellation token, so the run's token is given here.
/// The time of a checkpoint comes from the injected <see cref="TimeProvider"/>.
/// </remarks>
internal sealed class PortCheckpointStore(IPlanningCheckpointStore port, TimeProvider time, CancellationToken cancellationToken)
    : ICheckpointStore<JsonElement>
{
    public static PlanningRunId RunOf(string sessionId) => new(Guid.Parse(sessionId));

    public static string SessionOf(PlanningRunId runId) => runId.Value.ToString("D");

    public async ValueTask<CheckpointInfo> CreateCheckpointAsync(string sessionId, JsonElement value, CheckpointInfo? parent = null)
    {
        CheckpointInfo info = new(sessionId, Guid.NewGuid().ToString("N"));
        WorkflowCheckpointRecord record = new(info.CheckpointId, parent?.CheckpointId, value, time.GetUtcNow());
        await port.SaveAsync(RunOf(sessionId), record, cancellationToken);

        return info;
    }

    public async ValueTask<JsonElement> RetrieveCheckpointAsync(string sessionId, CheckpointInfo key)
    {
        ArgumentNullException.ThrowIfNull(key);

        WorkflowCheckpointRecord record = await port.FindAsync(RunOf(sessionId), key.CheckpointId, cancellationToken)
            ?? throw new KeyNotFoundException($"Checkpoint '{key.CheckpointId}' of run '{sessionId}' does not exist.");

        return record.Payload;
    }

    public async ValueTask<IEnumerable<CheckpointInfo>> RetrieveIndexAsync(string sessionId, CheckpointInfo? withParent = null)
    {
        WorkflowCheckpointRecord? latest = await port.FindLatestAsync(RunOf(sessionId), cancellationToken);
        if (latest is null || (withParent is not null && latest.ParentCheckpointId != withParent.CheckpointId))
        {
            return [];
        }

        return [new CheckpointInfo(sessionId, latest.CheckpointId)];
    }
}
