using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Contracts.Repositories.Plans;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Infrastructure.Persistence.Configurations;

namespace ReqMapper.Infrastructure.Persistence.Repositories;

/// <summary>
/// Stores plan versions in PostgreSQL. It never filters by owner: the context's owner filter does (ADR 0012).
/// The content is the agents library's types, so it is stored as JSON in the version's shadow <c>Content</c>
/// column and read back whole.
/// </summary>
public sealed class PlanVersionRepository(ReqMapperDbContext context) : IPlanVersionRepository
{
    private static readonly JsonSerializerOptions _json = CreateJsonOptions();

    public Task<StoredPlanVersion?> FindLatestAsync(ProjectId projectId, CancellationToken cancellationToken) =>
        FirstAsync(context.PlanVersions.Where(version => version.ProjectId == projectId).OrderByDescending(version => version.Number), cancellationToken);

    public Task<StoredPlanVersion?> FindAsync(ProjectId projectId, PlanVersionId versionId, CancellationToken cancellationToken) =>
        FirstAsync(context.PlanVersions.Where(version => version.ProjectId == projectId && version.Id == versionId), cancellationToken);

    public async Task<int> NextNumberAsync(ProjectId projectId, CancellationToken cancellationToken)
    {
        int? highest = await context.PlanVersions
            .Where(version => version.ProjectId == projectId)
            .MaxAsync(version => (int?)version.Number, cancellationToken);

        return (highest ?? 0) + 1;
    }

    public void Add(PlanVersion version, PlanContent content)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(content);

        context.PlanVersions.Add(version);
        context.Entry(version).Property<string>(PlanVersionConfiguration.ContentColumn).CurrentValue =
            JsonSerializer.Serialize(content, _json);
    }

    public async Task<bool> TryAddAsync(PlanVersion version, PlanContent content, CancellationToken cancellationToken)
    {
        Add(version, content);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (PlanVersionNumberConflict.IsCausedBy(exception))
        {
            context.Entry(version).State = EntityState.Detached;
            return false;
        }
    }

    private static async Task<StoredPlanVersion?> FirstAsync(IQueryable<PlanVersion> query, CancellationToken cancellationToken)
    {
        var row = await query
            .AsNoTracking()
            .Select(version => new { Version = version, Json = EF.Property<string>(version, PlanVersionConfiguration.ContentColumn) })
            .FirstOrDefaultAsync(cancellationToken);

        return row is null
            ? null
            : new StoredPlanVersion(
                row.Version,
                JsonSerializer.Deserialize<PlanContent>(row.Json, _json)
                    ?? throw new InvalidOperationException("A stored plan is empty."));
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
