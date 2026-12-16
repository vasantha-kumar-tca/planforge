using System.Net.Sockets;
using Npgsql;

namespace PlanForge.Testing.Database;

/// <summary>
/// The local PostgreSQL server the database tests run against: the server named by the
/// <c>PLANFORGE_TEST_POSTGRES</c> environment variable (a full Npgsql connection string), or else
/// the development server that <c>compose.yaml</c> starts.
/// </summary>
public static class TestPostgresServer
{
    public const string ConnectionStringVariable = "PLANFORGE_TEST_POSTGRES";

    /// <summary>The compose server, with the dev-only credentials of <c>compose.yaml</c>. The admin database is <c>postgres</c>.</summary>
    public const string DefaultConnectionString =
        "Host=127.0.0.1;Port=5432;Database=postgres;Username=planforge;Password=planforge-dev-only";

    private const string StartCommand = "docker compose up -d --wait";

    // Npgsql applies this to the whole open, including the first-connection type loading. Right after the build, the test
    // classes of both database projects start at once and the machine is busy: 5 s was too tight, the one shared check failed
    // ("Timeout during reading attempt") and every database class of the process failed with it, in 0 ms.
    private const int ConnectTimeoutSeconds = 30;

    // DROP DATABASE forces a checkpoint, and the test classes of the whole solution drop their databases at about the same
    // time, so the checkpoints queue up. The default 30 s command timeout is too short for that queue on a Docker volume.
    private const int CommandTimeoutSeconds = 120;

    // One check per test process: when the server is down, every later test class fails at once
    // with the same message instead of waiting for its own connection attempt.
    private static readonly Lazy<Task> _reachableCheck = new(CheckReachableAsync);

    /// <summary>A connection string that can run CREATE DATABASE and DROP DATABASE.</summary>
    public static string AdminConnectionString { get; } = ReadAdminConnectionString();

    /// <exception cref="InvalidOperationException">When the server cannot be reached or rejects the login.</exception>
    public static Task EnsureReachableAsync(CancellationToken cancellationToken) =>
        _reachableCheck.Value.WaitAsync(cancellationToken);

    private static string ReadAdminConnectionString()
    {
        string? fromEnvironment = Environment.GetEnvironmentVariable(ConnectionStringVariable);
        string connectionString = string.IsNullOrWhiteSpace(fromEnvironment) ? DefaultConnectionString : fromEnvironment;

        return new NpgsqlConnectionStringBuilder(connectionString) { Timeout = ConnectTimeoutSeconds, CommandTimeout = CommandTimeoutSeconds }.ConnectionString;
    }

    private static async Task CheckReachableAsync()
    {
        var builder = new NpgsqlConnectionStringBuilder(AdminConnectionString);

        try
        {
            await using var connection = new NpgsqlConnection(AdminConnectionString);
            await connection.OpenAsync();
        }
        catch (PostgresException exception) when (exception.SqlState is PostgresErrorCodes.InvalidPassword or PostgresErrorCodes.InvalidAuthorizationSpecification)
        {
            throw new InvalidOperationException(
                $"Database tests failed: PostgreSQL at {builder.Host}:{builder.Port} rejected user '{builder.Username}'. "
                + $"Check {ConnectionStringVariable} or compose.yaml.",
                exception);
        }
        catch (Exception exception) when (exception is NpgsqlException or SocketException or TimeoutException)
        {
            throw new InvalidOperationException(
                $"Database tests failed: PostgreSQL is not reachable at {builder.Host}:{builder.Port}. Start PostgreSQL: {StartCommand}",
                exception);
        }
    }
}
