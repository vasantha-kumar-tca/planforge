using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Planning;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Infrastructure.Persistence.Configurations;
using ReqMapper.Infrastructure.Persistence.Planning;
using PlanningRunId = ReqMapper.Domain.Planning.PlanningRunId;

namespace ReqMapper.Infrastructure.Persistence.Repositories;

/// <summary>
/// Stores planning runs, their digests and their checkpoints in PostgreSQL. It never filters by owner:
/// the context's owner filter does (ADR 0012). The digest is the library's type, so it is stored as
/// JSON and read back whole.
/// </summary>
public sealed class PlanningRunRepository(ReqMapperDbContext context, TimeProvider timeProvider) : IPlanningRunRepository
{
    private static readonly JsonSerializerOptions _digestJson = CreateDigestJsonOptions();

    public Task<PlanningRun?> FindAsync(PlanningRunId id, CancellationToken cancellationToken) =>
        context.PlanningRuns.FirstOrDefaultAsync(run => run.Id == id, cancellationToken);

    public Task<bool> HasRunningRunAsync(ProjectId projectId, CancellationToken cancellationToken) =>
        context.PlanningRuns.AnyAsync(
            run => run.ProjectId == projectId && run.Status == PlanningRunStatus.Running, cancellationToken);

    public Task<bool> HasCheckpointAsync(PlanningRunId runId, CancellationToken cancellationToken) =>
        context.WorkflowCheckpoints.AnyAsync(checkpoint => checkpoint.RunId == runId, cancellationToken);

    public void Add(PlanningRun run) => context.PlanningRuns.Add(run);

    public void AddDigest(PlanningRunId runId, RequirementsDigest digest)
    {
        ArgumentNullException.ThrowIfNull(digest);

        string json = JsonSerializer.Serialize(digest, _digestJson);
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

        return json is null ? null : JsonSerializer.Deserialize<RequirementsDigest>(json, _digestJson);
    }

    public async Task SaveCompletedRunAsync(PlanningRunId runId, CancellationToken cancellationToken)
    {
        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        await context.WorkflowCheckpoints
            .Where(checkpoint => checkpoint.RunId == runId)
            .ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);

    public async Task<bool> TrySaveNewRunAsync(CancellationToken cancellationToken)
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

    private static bool IsSecondRunningRun(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: PlanningRunConfiguration.OneRunningRunPerProjectIndex,
        };

    private static JsonSerializerOptions CreateDigestJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
