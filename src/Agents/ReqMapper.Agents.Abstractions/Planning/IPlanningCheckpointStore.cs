namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>
/// A port the host implements: keeps the workflow's checkpoints of a run. The library saves and finds;
/// removing older checkpoints is the adapter's job inside <see cref="SaveAsync"/>.
/// </summary>
/// <remarks>
/// It is not called <c>ICheckpointStore</c>, so it is never confused with the workflow framework's own
/// store interface. Implementations are resolved from the run's scope, one user per scope.
/// </remarks>
public interface IPlanningCheckpointStore
{
    /// <summary>Saves a checkpoint of a run.</summary>
    /// <param name="runId">The run the checkpoint belongs to.</param>
    /// <param name="checkpoint">The checkpoint to keep.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>A task that completes when the checkpoint is saved.</returns>
    ValueTask SaveAsync(PlanningRunId runId, WorkflowCheckpointRecord checkpoint, CancellationToken cancellationToken);

    /// <summary>Finds one checkpoint of a run.</summary>
    /// <param name="runId">The run.</param>
    /// <param name="checkpointId">The checkpoint to find.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The checkpoint, or <see langword="null"/> when there is none. That is a normal state, not a failure.</returns>
    ValueTask<WorkflowCheckpointRecord?> FindAsync(PlanningRunId runId, string checkpointId, CancellationToken cancellationToken);

    /// <summary>Finds the newest checkpoint of a run.</summary>
    /// <param name="runId">The run.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The newest checkpoint, or <see langword="null"/> when the run has none.</returns>
    ValueTask<WorkflowCheckpointRecord?> FindLatestAsync(PlanningRunId runId, CancellationToken cancellationToken);
}
