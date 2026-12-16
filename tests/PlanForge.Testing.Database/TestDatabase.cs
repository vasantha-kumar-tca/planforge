using Npgsql;

namespace PlanForge.Testing.Database;

/// <summary>
/// One empty, throwaway database on the <see cref="TestPostgresServer"/>, named
/// <c>planforge_test_&lt;UTC time&gt;_&lt;random&gt;</c> so parallel test classes and test runs never meet.
/// The caller migrates it; disposing drops it. A cancelled or crashed run never disposes, so the first
/// database of each process first sweeps leftovers (<see cref="StaleTestDatabaseSweeper"/>): only idle
/// ones older than <see cref="StaleTestDatabasePolicy.MinimumAge"/>, so a run still going is safe.
/// </summary>
public sealed class TestDatabase : IAsyncDisposable
{
    // One sweep per test process, shared by every test class.
    private static readonly Lazy<Task> _staleSweep = new(() =>
        StaleTestDatabaseSweeper.SweepAsync(TestPostgresServer.AdminConnectionString, TimeProvider.System.GetUtcNow(), CancellationToken.None));

    // Every test class has its own database and so its own connection pool, and the classes of both database test projects
    // run at the same time. Npgsql allows 100 connections per pool and the compose server only 100 in all, so unbounded
    // pools exhaust the server ("53300: too many clients already") and fail whole classes at once. A small cap keeps
    // the sum of all pools well below max_connections; a test that needs more connections than this simply waits for one.
    private const int MaximumPoolSize = 4;

    private readonly string _name;

    private TestDatabase(string name, string connectionString)
    {
        _name = name;
        ConnectionString = connectionString;
    }

    /// <summary>Connects to this database as the server's admin user.</summary>
    public string ConnectionString { get; }

    public static async Task<TestDatabase> CreateAsync(CancellationToken cancellationToken)
    {
        await TestPostgresServer.EnsureReachableAsync(cancellationToken);
        await _staleSweep.Value.WaitAsync(cancellationToken);

        string name = StaleTestDatabasePolicy.NewName(TimeProvider.System.GetUtcNow());
        await ExecuteOnServerAsync($"CREATE DATABASE {Quote(name)}", cancellationToken);

        string connectionString = new NpgsqlConnectionStringBuilder(TestPostgresServer.AdminConnectionString) { Database = name, MaxPoolSize = MaximumPoolSize }.ConnectionString;
        return new TestDatabase(name, connectionString);
    }

    public async ValueTask DisposeAsync()
    {
        // Pooled connections would keep the database busy; FORCE also ends any a test left open.
        using (var connection = new NpgsqlConnection(ConnectionString))
        {
            NpgsqlConnection.ClearPool(connection);
        }

        await ExecuteOnServerAsync($"DROP DATABASE IF EXISTS {Quote(_name)} WITH (FORCE)", CancellationToken.None);
    }

    // CREATE and DROP DATABASE cannot take parameters, so the name is quoted as an identifier.
    internal static string Quote(string identifier) => new NpgsqlCommandBuilder().QuoteIdentifier(identifier);

    private static async Task ExecuteOnServerAsync(string sql, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(TestPostgresServer.AdminConnectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
