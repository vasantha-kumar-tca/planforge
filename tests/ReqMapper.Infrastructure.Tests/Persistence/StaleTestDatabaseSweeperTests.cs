using Npgsql;
using ReqMapper.Testing.Database;

namespace ReqMapper.Infrastructure.Tests.Persistence;

public sealed class StaleTestDatabaseSweeperTests
{
    [Fact]
    public async Task Drops_an_idle_stale_database_and_keeps_a_fresh_one()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await TestPostgresServer.EnsureReachableAsync(cancellationToken);
        DateTimeOffset now = TimeProvider.System.GetUtcNow();
        string stale = StaleTestDatabasePolicy.NewName(now - StaleTestDatabasePolicy.MinimumAge - TimeSpan.FromHours(1));
        string fresh = StaleTestDatabasePolicy.NewName(now);
        await CreateAsync(stale, cancellationToken);
        await CreateAsync(fresh, cancellationToken);

        try
        {
            IReadOnlyList<string> dropped = await StaleTestDatabaseSweeper.SweepAsync(TestPostgresServer.AdminConnectionString, now, cancellationToken);

            dropped.ShouldContain(stale);
            dropped.ShouldNotContain(fresh);
            (await ExistsAsync(stale, cancellationToken)).ShouldBeFalse();
            (await ExistsAsync(fresh, cancellationToken)).ShouldBeTrue();
        }
        finally
        {
            await DropAsync(stale);
            await DropAsync(fresh);
        }
    }

    [Fact]
    public async Task Drops_an_idle_old_format_database()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await TestPostgresServer.EnsureReachableAsync(cancellationToken);
        string oldFormat = StaleTestDatabasePolicy.NamePrefix + Guid.NewGuid().ToString("N")[..12];
        await CreateAsync(oldFormat, cancellationToken);

        try
        {
            IReadOnlyList<string> dropped = await StaleTestDatabaseSweeper.SweepAsync(
                TestPostgresServer.AdminConnectionString, TimeProvider.System.GetUtcNow(), cancellationToken);

            dropped.ShouldContain(oldFormat);
            (await ExistsAsync(oldFormat, cancellationToken)).ShouldBeFalse();
        }
        finally
        {
            await DropAsync(oldFormat);
        }
    }

    [Fact]
    public async Task Keeps_a_stale_named_database_that_has_an_open_connection()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await TestPostgresServer.EnsureReachableAsync(cancellationToken);
        DateTimeOffset now = TimeProvider.System.GetUtcNow();
        string stale = StaleTestDatabasePolicy.NewName(now - StaleTestDatabasePolicy.MinimumAge - TimeSpan.FromHours(1));
        string oldFormat = StaleTestDatabasePolicy.NamePrefix + Guid.NewGuid().ToString("N")[..12];
        await CreateAsync(stale, cancellationToken);
        await CreateAsync(oldFormat, cancellationToken);

        try
        {
            await using NpgsqlConnection staleConnection = await OpenAsync(stale, cancellationToken);
            await using NpgsqlConnection oldFormatConnection = await OpenAsync(oldFormat, cancellationToken);

            IReadOnlyList<string> dropped = await StaleTestDatabaseSweeper.SweepAsync(TestPostgresServer.AdminConnectionString, now, cancellationToken);

            dropped.ShouldNotContain(stale);
            dropped.ShouldNotContain(oldFormat);
            (await ExistsAsync(stale, cancellationToken)).ShouldBeTrue();
            (await ExistsAsync(oldFormat, cancellationToken)).ShouldBeTrue();
        }
        finally
        {
            await DropAsync(stale);
            await DropAsync(oldFormat);
        }
    }

    [Fact]
    public async Task Leaves_a_database_that_is_not_a_test_database_alone()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await TestPostgresServer.EnsureReachableAsync(cancellationToken);
        DateTimeOffset now = TimeProvider.System.GetUtcNow();
        string agedTestName = StaleTestDatabasePolicy.NewName(now - StaleTestDatabasePolicy.MinimumAge - TimeSpan.FromHours(1));
        string probe = "reqmapper_spec_" + agedTestName[StaleTestDatabasePolicy.NamePrefix.Length..];
        await CreateAsync(probe, cancellationToken);

        try
        {
            // The real time: the sweep runs on the shared server, and a time far in the future would also drop the
            // databases of test classes running right now. The probe is old enough to be stale if it carried the
            // test prefix, so only its name can spare it.
            IReadOnlyList<string> dropped = await StaleTestDatabaseSweeper.SweepAsync(
                TestPostgresServer.AdminConnectionString, now, cancellationToken);

            dropped.ShouldNotContain(probe);
            (await ExistsAsync(probe, cancellationToken)).ShouldBeTrue();
        }
        finally
        {
            await DropAsync(probe);
        }
    }

    [Fact]
    public async Task Reports_what_failed_when_the_server_cannot_be_reached()
    {
        string unreachable = new NpgsqlConnectionStringBuilder(TestPostgresServer.AdminConnectionString)
        {
            Host = "localhost",
            Port = 1,
            Timeout = 2,
        }.ConnectionString;

        InvalidOperationException exception = await Should.ThrowAsync<InvalidOperationException>(() =>
            StaleTestDatabaseSweeper.SweepAsync(unreachable, TimeProvider.System.GetUtcNow(), TestContext.Current.CancellationToken));

        exception.Message.ShouldBe("Stale test database sweep failed");
        exception.InnerException.ShouldBeAssignableTo<NpgsqlException>();
    }

    // Pooling is off so disposing the connection really closes it and the test can drop the database.
    private static async Task<NpgsqlConnection> OpenAsync(string database, CancellationToken cancellationToken)
    {
        var builder = new NpgsqlConnectionStringBuilder(TestPostgresServer.AdminConnectionString) { Database = database, Pooling = false };
        var connection = new NpgsqlConnection(builder.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    private static Task CreateAsync(string name, CancellationToken cancellationToken) =>
        RunAsync($"CREATE DATABASE \"{name}\"", cancellationToken);

    private static Task DropAsync(string name) =>
        RunAsync($"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)", CancellationToken.None);

    private static async Task RunAsync(string sql, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(TestPostgresServer.AdminConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<bool> ExistsAsync(string name, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(TestPostgresServer.AdminConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("SELECT count(*) FROM pg_database WHERE datname = @name", connection);
        command.Parameters.AddWithValue("name", name);
        return (long)(await command.ExecuteScalarAsync(cancellationToken) ?? 0L) == 1;
    }
}
