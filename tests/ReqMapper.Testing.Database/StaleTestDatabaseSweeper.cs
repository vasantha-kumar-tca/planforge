using Npgsql;

namespace ReqMapper.Testing.Database;

/// <summary>Drops test databases that earlier runs left behind (cancelled, timed out or crashed before DisposeAsync).</summary>
public static class StaleTestDatabaseSweeper
{
    private const string ListCandidatesSql = """
        SELECT d.datname, (SELECT count(*) FROM pg_stat_activity a WHERE a.datname = d.datname)
        FROM pg_database d
        WHERE d.datname LIKE @pattern
        """;

    /// <returns>The names of the databases dropped.</returns>
    public static async Task<IReadOnlyList<string>> SweepAsync(
        string adminConnectionString, DateTimeOffset now, CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = new NpgsqlConnection(adminConnectionString);
            await connection.OpenAsync(cancellationToken);

            var dropped = new List<string>();
            foreach (string name in await FindStaleAsync(connection, now, cancellationToken))
            {
                if (await TryDropAsync(connection, name, cancellationToken))
                {
                    dropped.Add(name);
                }
            }

            return dropped;
        }
        catch (NpgsqlException exception)
        {
            throw new InvalidOperationException("Stale test database sweep failed", exception);
        }
    }

    private static async Task<List<string>> FindStaleAsync(NpgsqlConnection connection, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(ListCandidatesSql, connection);
        command.Parameters.AddWithValue("pattern", StaleTestDatabasePolicy.NamePrefixLikePattern);

        var stale = new List<string>();
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            string name = reader.GetString(0);
            if (StaleTestDatabasePolicy.IsStale(name, now, (int)reader.GetInt64(1)))
            {
                stale.Add(name);
            }
        }

        return stale;
    }

    // Another process may drop or reconnect to the database between the check and the drop. That is
    // not a test failure, but it must not be silent either, so the reason goes to standard error.
    // Old-format names have no age guard, so a run on older code may have just created one: they get a
    // plain DROP, which fails while anyone is connected. Aged new-format names may use FORCE.
    private static async Task<bool> TryDropAsync(NpgsqlConnection connection, string name, CancellationToken cancellationToken)
    {
        string options = StaleTestDatabasePolicy.IsOldFormat(name) ? string.Empty : " WITH (FORCE)";
        try
        {
            await using var command = new NpgsqlCommand($"DROP DATABASE IF EXISTS {TestDatabase.Quote(name)}{options}", connection);
            await command.ExecuteNonQueryAsync(cancellationToken);
            return true;
        }
        catch (PostgresException exception)
        {
            await Console.Error.WriteLineAsync($"Could not drop stale test database '{name}': {exception.MessageText}");
            return false;
        }
    }
}
