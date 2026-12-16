using Npgsql;

namespace PlanForge.Infrastructure.Persistence;

/// <summary>
/// Turns "the database is not there" into one clear startup failure (D14). Nothing in the app works
/// without the database, so there is no retry: a stopped local server refuses the connection at once.
/// The message names host, port, database and user, and never the password.
/// </summary>
public static class DatabaseConnectionFailure
{
    private const string StartCommand = "docker compose up -d --wait";

    /// <summary>
    /// True for a connection that could not be made, or a login the server refused. Any other
    /// PostgreSQL error (a bad migration, say) is a different problem and is not translated.
    /// </summary>
    public static bool Matches(NpgsqlException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return exception is not PostgresException postgres || IsRejectedLogin(postgres);
    }

    public static InvalidOperationException CreateException(NpgsqlException exception, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(exception);
        var connection = new NpgsqlConnectionStringBuilder(connectionString);

        string message = exception is PostgresException
            ? $"PostgreSQL at {connection.Host}:{connection.Port} rejected the login for user '{connection.Username}'. "
              + "Check Persistence:ConnectionString (user secrets) against compose.yaml."
            : $"PostgreSQL is not reachable at {connection.Host}:{connection.Port} "
              + $"(database '{connection.Database}', user '{connection.Username}'). "
              + $"Start it with '{StartCommand}' from the repository root, then start the API again.";

        return new InvalidOperationException(message, exception);
    }

    private static bool IsRejectedLogin(PostgresException exception) =>
        exception.SqlState is PostgresErrorCodes.InvalidPassword or PostgresErrorCodes.InvalidAuthorizationSpecification;
}
