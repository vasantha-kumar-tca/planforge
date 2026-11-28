using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using ReqMapper.Infrastructure.Persistence.Seeding;

namespace ReqMapper.Infrastructure.Persistence;

/// <summary>
/// Brings the database up to date when the app starts, and gives a brand-new database the sample
/// team (D5). It runs in <see cref="StartAsync"/>, so the app serves no request before the schema exists.
/// </summary>
public sealed partial class DatabaseInitializer(
    IServiceScopeFactory scopeFactory,
    IOptions<PersistenceOptions> options,
    ILogger<DatabaseInitializer> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        bool createdDatabase = await MigrateOrExplainAsync(cancellationToken);

        if (createdDatabase && options.Value.SeedSampleTeam)
        {
            await SeedSampleTeamAsync(cancellationToken);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task<bool> MigrateOrExplainAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await MigrateAsync(cancellationToken);
        }
        catch (NpgsqlException exception) when (DatabaseConnectionFailure.Matches(exception))
        {
            throw DatabaseConnectionFailure.CreateException(exception, options.Value.ConnectionString);
        }
    }

    /// <returns><see langword="true"/> when no migration had been applied before, so this start created the database.</returns>
    private async Task<bool> MigrateAsync(CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReqMapperDbContext>();

        IEnumerable<string> applied = await context.Database.GetAppliedMigrationsAsync(cancellationToken);
        bool createdDatabase = !applied.Any();

        await context.Database.MigrateAsync(cancellationToken);
        LogMigrated(logger, createdDatabase);

        return createdDatabase;
    }

    private async Task SeedSampleTeamAsync(CancellationToken cancellationToken)
    {
        LogSeeding(logger);

        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        var seeder = scope.ServiceProvider.GetRequiredService<SampleTeamSeeder>();

        int added = await seeder.SeedAsync(cancellationToken);
        LogSeeded(logger, added);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Database is up to date (new database: {CreatedDatabase}).")]
    private static partial void LogMigrated(ILogger logger, bool createdDatabase);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Adding the sample team to the new database. This happens once; if it fails, run 'docker compose down -v' and start again.")]
    private static partial void LogSeeding(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Added {Count} sample team members.")]
    private static partial void LogSeeded(ILogger logger, int count);
}
