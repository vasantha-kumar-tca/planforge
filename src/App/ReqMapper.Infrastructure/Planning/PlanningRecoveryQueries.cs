using Microsoft.EntityFrameworkCore;
using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Domain.Planning;
using ReqMapper.Infrastructure.Persistence;

namespace ReqMapper.Infrastructure.Planning;

/// <summary>
/// Startup recovery has no current user and must see every owner's running planning runs (ADR 0026,
/// ADR 0012). It reads run IDs and owners only. Like <c>IngestionRecoveryQueries</c> it is on the
/// architecture test's allow-list for <c>IgnoreQueryFilters</c>, and nothing in a request can reach it.
/// </summary>
public sealed class PlanningRecoveryQueries(ReqMapperDbContext context)
{
    /// <summary>The running runs of all owners, oldest first so they resume in start order.</summary>
    public async Task<IReadOnlyList<PlanningRunRef>> ListRunningAsync(CancellationToken cancellationToken) =>
        await context.PlanningRuns
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(run => run.Status == PlanningRunStatus.Running)
            .OrderBy(run => run.CreatedAt)
            .ThenBy(run => run.Id)
            .Select(run => new PlanningRunRef(run.Id, run.OwnerId))
            .ToListAsync(cancellationToken);
}
