using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Tests.TestDoubles;

/// <summary>A host checkpoint store for tests: keeps every record in memory, newest last.</summary>
internal sealed class InMemoryCheckpointStore : IPlanningCheckpointStore
{
    public List<(PlanningRunId RunId, WorkflowCheckpointRecord Record)> Saved { get; } = [];

    public ValueTask SaveAsync(PlanningRunId runId, WorkflowCheckpointRecord checkpoint, CancellationToken cancellationToken)
    {
        lock (Saved)
        {
            Saved.Add((runId, checkpoint));
        }

        return ValueTask.CompletedTask;
    }

    public ValueTask<WorkflowCheckpointRecord?> FindAsync(PlanningRunId runId, string checkpointId, CancellationToken cancellationToken)
    {
        lock (Saved)
        {
            return ValueTask.FromResult(Saved.Select(item => item.Record).LastOrDefault(record => record.CheckpointId == checkpointId));
        }
    }

    public ValueTask<WorkflowCheckpointRecord?> FindLatestAsync(PlanningRunId runId, CancellationToken cancellationToken)
    {
        lock (Saved)
        {
            return ValueTask.FromResult(Saved.Where(item => item.RunId == runId).Select(item => item.Record).LastOrDefault());
        }
    }
}
