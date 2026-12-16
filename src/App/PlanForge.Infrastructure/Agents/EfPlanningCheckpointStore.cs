using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Contracts.Services.Ownership;
using PlanForge.Domain.Planning;
using PlanForge.Infrastructure.Persistence;
using DomainRunId = PlanForge.Domain.Planning.PlanningRunId;
using LibraryRunId = PlanForge.Agents.Abstractions.Planning.PlanningRunId;

namespace PlanForge.Infrastructure.Agents;

/// <summary>
/// Adapter: keeps a run's workflow checkpoints in PostgreSQL. Saving a checkpoint deletes the run's
/// older ones in the same transaction, so a run holds one checkpoint at a time (ADR 0026). It uses its
/// own short-lived context per call: the workflow saves checkpoints while the run's consumer writes
/// progress through the scoped context.
/// </summary>
public sealed class EfPlanningCheckpointStore(
    IDbContextFactory<PlanForgeDbContext> contextFactory,
    ICurrentUser currentUser) : IPlanningCheckpointStore
{
    public async ValueTask SaveAsync(LibraryRunId runId, WorkflowCheckpointRecord checkpoint, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(checkpoint);

        DomainRunId id = new(runId.Value);
        await using PlanForgeDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        // Saving the same checkpoint again replaces it, so a retried save is harmless.
        await context.WorkflowCheckpoints
            .Where(existing => existing.RunId == id)
            .ExecuteDeleteAsync(cancellationToken);
        context.WorkflowCheckpoints.Add(WorkflowCheckpoint.Create(
            currentUser.Id,
            id,
            checkpoint.CheckpointId,
            checkpoint.ParentCheckpointId,
            checkpoint.Payload.GetRawText(),
            checkpoint.CreatedAt));
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async ValueTask<WorkflowCheckpointRecord?> FindAsync(
        LibraryRunId runId, string checkpointId, CancellationToken cancellationToken)
    {
        DomainRunId id = new(runId.Value);
        await using PlanForgeDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken);
        WorkflowCheckpoint? checkpoint = await context.WorkflowCheckpoints
            .AsNoTracking()
            .FirstOrDefaultAsync(existing => existing.RunId == id && existing.CheckpointId == checkpointId, cancellationToken);
        return checkpoint is null ? null : ToRecord(checkpoint);
    }

    public async ValueTask<WorkflowCheckpointRecord?> FindLatestAsync(LibraryRunId runId, CancellationToken cancellationToken)
    {
        DomainRunId id = new(runId.Value);
        await using PlanForgeDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken);
        WorkflowCheckpoint? checkpoint = await context.WorkflowCheckpoints
            .AsNoTracking()
            .Where(existing => existing.RunId == id)
            .OrderByDescending(existing => existing.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        return checkpoint is null ? null : ToRecord(checkpoint);
    }

    private static WorkflowCheckpointRecord ToRecord(WorkflowCheckpoint checkpoint)
    {
        using JsonDocument payload = JsonDocument.Parse(checkpoint.Payload);
        return new WorkflowCheckpointRecord(
            checkpoint.CheckpointId,
            checkpoint.ParentCheckpointId,
            payload.RootElement.Clone(),
            checkpoint.CreatedAt);
    }
}
