using Npgsql;

namespace ReqMapper.Testing.Database;

/// <summary>
/// One empty, throwaway database on the <see cref="TestPostgresServer"/>, named
/// <c>reqmapper_test_&lt;random&gt;</c> so parallel test classes and test runs never meet.
/// The caller migrates it; disposing drops it.
/// </summary>
public sealed class TestDatabase : IAsyncDisposable
{
    private const string NamePrefix = "reqmapper_test_";
    private const int RandomCharacters = 12;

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

        string name = NamePrefix + Guid.NewGuid().ToString("N")[..RandomCharacters];
        await ExecuteOnServerAsync($"CREATE DATABASE {Quote(name)}", cancellationToken);

        string connectionString = new NpgsqlConnectionStringBuilder(TestPostgresServer.AdminConnectionString) { Database = name }.ConnectionString;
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
    private static string Quote(string identifier) => new NpgsqlCommandBuilder().QuoteIdentifier(identifier);

    private static async Task ExecuteOnServerAsync(string sql, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(TestPostgresServer.AdminConnectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
