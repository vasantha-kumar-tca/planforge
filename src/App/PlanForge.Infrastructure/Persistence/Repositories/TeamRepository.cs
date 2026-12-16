using Microsoft.EntityFrameworkCore;
using Npgsql;
using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Domain.ResourcePool;
using PlanForge.Infrastructure.Persistence.Configurations;

namespace PlanForge.Infrastructure.Persistence.Repositories;

/// <summary>
/// Stores teams in PostgreSQL. It never filters by owner: the context's owner filter does, so
/// another owner's teams are simply not there (ADR 0012).
/// </summary>
public sealed class TeamRepository(PlanForgeDbContext context) : ITeamRepository
{
    public async Task<IReadOnlyList<TeamWithMemberCount>> ListWithMemberCountsAsync(CancellationToken cancellationToken)
    {
        List<Team> teams = await context.Teams.AsNoTracking().ToListAsync(cancellationToken);
        List<TeamId?> assigned = await context.TeamMembers
            .Where(member => member.TeamId != null)
            .Select(member => member.TeamId)
            .ToListAsync(cancellationToken);
        Dictionary<TeamId, int> counts = assigned
            .OfType<TeamId>()
            .GroupBy(teamId => teamId)
            .ToDictionary(group => group.Key, group => group.Count());

        return [.. teams.Select(team => new TeamWithMemberCount(team, counts.GetValueOrDefault(team.Id)))];
    }

    public Task<Team?> FindAsync(TeamId id, CancellationToken cancellationToken) =>
        context.Teams.FirstOrDefaultAsync(team => team.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Team>> ListByIdsAsync(IReadOnlyList<TeamId> ids, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ids);

        return await context.Teams.Where(team => ids.Contains(team.Id)).ToListAsync(cancellationToken);
    }

    public Task<bool> NameExistsAsync(TeamName name, TeamId? except, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);

        string key = name.Key;
        return context.Teams.AnyAsync(
            team => EF.Property<string>(team, TeamConfiguration.NameKeyColumn) == key && (except == null || team.Id != except.Value),
            cancellationToken);
    }

    public void Add(Team team) => context.Teams.Add(team);

    public void Remove(Team team) => context.Teams.Remove(team);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);

    public async Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (IsNameTaken(exception))
        {
            return false;
        }
    }

    private static bool IsNameTaken(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: TeamConfiguration.UniqueNameIndex,
        };
}
