using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Infrastructure.Persistence.Configurations;
using PlanForge.Infrastructure.Persistence.Planning;

using PlanningRunId = PlanForge.Domain.Planning.PlanningRunId;

namespace PlanForge.Infrastructure.Persistence.Repositories;

/// <summary>
/// Stores planning runs, their digests, their blueprints and their checkpoints in PostgreSQL. It never
/// filters by owner: the context's owner filter does (ADR 0012). The digest and the blueprint are the
/// library's types, so they are stored as JSON and read back whole.
/// </summary>
public sealed class PlanningRunRepository(PlanForgeDbContext context, TimeProvider timeProvider) : IPlanningRunRepository
{
    private static readonly JsonSerializerOptions _json = CreateJsonOptions();

    public Task<PlanningRun?> FindAsync(PlanningRunId id, CancellationToken cancellationToken) =>
        context.PlanningRuns.FirstOrDefaultAsync(run => run.Id == id, cancellationToken);

    public Task<PlanningRun?> ReloadAsync(PlanningRunId id, CancellationToken cancellationToken)
    {
        context.ChangeTracker.Clear();
        return FindAsync(id, cancellationToken);
    }

    public Task<PlanningRun?> FindLatestAsync(ProjectId projectId, CancellationToken cancellationToken) =>
        context.PlanningRuns
            .Where(run => run.ProjectId == projectId)
            .OrderByDescending(run => run.CreatedAt)
            .ThenByDescending(run => run.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<PlanningRunId, PlanningScope>> FindScopesAsync(
        IReadOnlyCollection<PlanningRunId> runIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(runIds);

        return await context.PlanningRuns
            .AsNoTracking()
            .Where(run => runIds.Contains(run.Id))
            .Select(run => new { run.Id, run.Scope })
            .ToDictionaryAsync(row => row.Id, row => row.Scope, cancellationToken);
    }

    public Task<bool> HasRunningRunAsync(ProjectId projectId, CancellationToken cancellationToken) =>
        context.PlanningRuns.AnyAsync(
            run => run.ProjectId == projectId && run.Status == PlanningRunStatus.Running, cancellationToken);

    public Task<bool> HasCheckpointAsync(PlanningRunId runId, CancellationToken cancellationToken) =>
        context.WorkflowCheckpoints.AnyAsync(checkpoint => checkpoint.RunId == runId, cancellationToken);

    public void Add(PlanningRun run) => context.PlanningRuns.Add(run);

    public void AddDigest(PlanningRunId runId, RequirementsDigest digest)
    {
        ArgumentNullException.ThrowIfNull(digest);

        string json = JsonSerializer.Serialize(digest, _json);
        context.Set<StoredPlanningDigest>().Add(
            new StoredPlanningDigest(runId, context.CurrentOwnerId, json, timeProvider.GetUtcNow()));
    }

    public async Task<RequirementsDigest?> FindDigestAsync(PlanningRunId runId, CancellationToken cancellationToken)
    {
        string? json = await context.Set<StoredPlanningDigest>()
            .AsNoTracking()
            .Where(digest => digest.RunId == runId)
            .Select(digest => digest.Json)
            .FirstOrDefaultAsync(cancellationToken);

        return json is null ? null : JsonSerializer.Deserialize<RequirementsDigest>(json, _json);
    }

    public async Task<StoredBlueprint?> FindBlueprintAsync(PlanningRunId runId, CancellationToken cancellationToken)
    {
        StoredPlanningBlueprint? stored = await context.Set<StoredPlanningBlueprint>()
            .AsNoTracking()
            .FirstOrDefaultAsync(blueprint => blueprint.RunId == runId, cancellationToken);

        return stored is null
            ? null
            : new StoredBlueprint(
                DeserializeBlueprint(stored.ProposedJson),
                stored.ApprovedJson is null ? null : DeserializeBlueprint(stored.ApprovedJson),
                stored.ApprovedAt);
    }

    public async Task StoreProposedBlueprintAsync(PlanningRunId runId, TechBlueprint blueprint, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(blueprint);

        string json = JsonSerializer.Serialize(blueprint, _json);
        StoredPlanningBlueprint? existing = await context.Set<StoredPlanningBlueprint>()
            .FirstOrDefaultAsync(stored => stored.RunId == runId, cancellationToken);
        if (existing is null)
        {
            context.Set<StoredPlanningBlueprint>().Add(
                new StoredPlanningBlueprint(runId, context.CurrentOwnerId, json, timeProvider.GetUtcNow()));
            return;
        }

        // A restart between the decision and the approval proposes again: the earlier decision no longer applies.
        existing.ProposedJson = json;
        existing.ApprovedJson = null;
        existing.ApprovedAt = null;
    }

    public async Task StoreApprovedBlueprintAsync(
        PlanningRunId runId, TechBlueprint blueprint, DateTimeOffset approvedAt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(blueprint);

        StoredPlanningBlueprint stored = await context.Set<StoredPlanningBlueprint>()
            .FirstOrDefaultAsync(candidate => candidate.RunId == runId, cancellationToken)
            ?? throw new InvalidOperationException($"Planning run {runId.Value} has no proposed blueprint to approve.");

        stored.ApprovedJson = JsonSerializer.Serialize(blueprint, _json);
        stored.ApprovedAt = approvedAt;
    }

    public async Task<bool> SaveFinishedRunAsync(PlanningRunId runId, CancellationToken cancellationToken)
    {
        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (PlanVersionNumberConflict.IsCausedBy(exception))
        {
            DiscardUnsavedFinish(runId);
            return false;
        }

        await context.WorkflowCheckpoints
            .Where(checkpoint => checkpoint.RunId == runId)
            .ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    // Forgets the refused plan version and the run's unsaved finish, so the caller can load the run again as it
    // was saved (still running) and finish it once more with a new number.
    private void DiscardUnsavedFinish(PlanningRunId runId)
    {
        List<EntityEntry> unsaved =
        [
            .. context.ChangeTracker.Entries<PlanVersion>().Where(entry => entry.State == EntityState.Added),
            .. context.ChangeTracker.Entries<PlanningRun>().Where(entry => entry.Entity.Id == runId),
        ];

        foreach (EntityEntry entry in unsaved)
        {
            entry.State = EntityState.Detached;
        }
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);

    public async Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (IsSecondRunningRun(exception))
        {
            return false;
        }
    }

    private static TechBlueprint DeserializeBlueprint(string json) =>
        JsonSerializer.Deserialize<TechBlueprint>(json, _json)
        ?? throw new InvalidOperationException("A stored blueprint is empty.");

    private static bool IsSecondRunningRun(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: PlanningRunConfiguration.OneRunningRunPerProjectIndex,
        };

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
