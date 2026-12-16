using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using PlanForge.Application.Contracts.Repositories.SkillAliases;

namespace PlanForge.Infrastructure.Persistence.Repositories;

/// <summary>
/// A transaction holding a PostgreSQL transaction-scoped advisory lock keyed on the owner. PostgreSQL
/// releases the lock when the transaction ends, so a crashed request can never leave it held. The
/// lock key is a hash of the owner, so two owners can share a key; that only makes them wait for
/// each other, it never makes the check wrong.
/// </summary>
internal sealed class ConfirmedGroupsChange : IConfirmedGroupsChange
{
    private readonly PlanForgeDbContext _context;
    private readonly IDbContextTransaction _transaction;

    private ConfirmedGroupsChange(PlanForgeDbContext context, IDbContextTransaction transaction)
    {
        _context = context;
        _transaction = transaction;
    }

    public static async Task<ConfirmedGroupsChange> BeginAsync(PlanForgeDbContext context, CancellationToken cancellationToken)
    {
        IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        string lockName = $"skill-alias-groups:{context.CurrentOwnerId.Value}";

        try
        {
            await context.Database.ExecuteSqlAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({lockName}, 0))", cancellationToken);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }

        return new ConfirmedGroupsChange(context, transaction);
    }

    public async Task CommitAsync(CancellationToken cancellationToken)
    {
        await _context.SaveChangesAsync(cancellationToken);
        await _transaction.CommitAsync(cancellationToken);
    }

    public ValueTask DisposeAsync() => _transaction.DisposeAsync();
}
