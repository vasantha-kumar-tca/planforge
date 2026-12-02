using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Services.Ownership;
using ReqMapper.Domain.Planning;
using ReqMapper.Infrastructure.Persistence;

using LibraryRunId = ReqMapper.Agents.Abstractions.Planning.PlanningRunId;
using DomainRunId = ReqMapper.Domain.Planning.PlanningRunId;

namespace ReqMapper.Infrastructure.Agents;

/// <summary>
/// Adapter: keeps a run's workflow checkpoints in PostgreSQL. Saving a checkpoint deletes the run's
/// older ones in the same transaction, so a run holds one checkpoint at a time (ADR 0026). It uses its
/// own short-lived context per call: the workflow saves checkpoints while the run's consumer writes
/// progress through the scoped context.
/// </summary>
public sealed class EfPlanningCheckpointStore(
    IDbContextFactory<ReqMapperDbContext> contextFactory,
    ICurrentUser currentUser) : IPlanningCheckpointStore
{
    public async ValueTask SaveAsync(LibraryRunId runId, WorkflowCheckpointRecord checkpoint, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(checkpoint);

        DomainRunId id = new(runId.Value);
        await using ReqMapperDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken);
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
        await using ReqMapperDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken);
        WorkflowCheckpoint? checkpoint = await context.WorkflowCheckpoints
            .AsNoTracking()
            .FirstOrDefaultAsync(existing => existing.RunId == id && existing.CheckpointId == checkpointId, cancellationToken);
        return checkpoint is null ? null : ToRecord(checkpoint);
    }

    public async ValueTask<WorkflowCheckpointRecord?> FindLatestAsync(LibraryRunId runId, CancellationToken cancellationToken)
    {
        DomainRunId id = new(runId.Value);
        await using ReqMapperDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken);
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
