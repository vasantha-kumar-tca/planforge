using System.Net.Sockets;
using Npgsql;
using ReqMapper.Infrastructure.Persistence;

namespace ReqMapper.Infrastructure.Tests.Persistence;

/// <summary>D14: the startup message for an unreachable database. No server is needed.</summary>
public sealed class DatabaseConnectionFailureTests
{
    private const string Password = "s3cret-pass-word";

    private const string ConnectionString =
        $"Host=127.0.0.1;Port=5432;Database=reqmapper;Username=reqmapper;Password={Password}";

    private static readonly NpgsqlException _refused = new("Failed to connect.", new SocketException());

    [Fact]
    public void A_refused_connection_says_the_server_is_not_reachable_and_how_to_start_it()
    {
        InvalidOperationException error = DatabaseConnectionFailure.CreateException(_refused, ConnectionString);

        error.Message.ShouldBe(
            "PostgreSQL is not reachable at 127.0.0.1:5432 (database 'reqmapper', user 'reqmapper'). "
            + "Start it with 'docker compose up -d --wait' from the repository root, then start the API again.");
        error.InnerException.ShouldBeSameAs(_refused);
    }

    [Theory]
    [InlineData(PostgresErrorCodes.InvalidPassword)]
    [InlineData(PostgresErrorCodes.InvalidAuthorizationSpecification)]
    public void A_rejected_login_says_so_and_names_the_user(string sqlState)
    {
        PostgresException rejected = PostgresError(sqlState);

        InvalidOperationException error = DatabaseConnectionFailure.CreateException(rejected, ConnectionString);

        error.Message.ShouldBe(
            "PostgreSQL at 127.0.0.1:5432 rejected the login for user 'reqmapper'. "
            + "Check Persistence:ConnectionString (user secrets) against compose.yaml.");
    }

    [Fact]
    public void The_password_is_never_in_the_message()
    {
        string notReachable = DatabaseConnectionFailure.CreateException(_refused, ConnectionString).Message;
        string rejected = DatabaseConnectionFailure.CreateException(PostgresError(PostgresErrorCodes.InvalidPassword), ConnectionString).Message;

        notReachable.ShouldNotContain(Password);
        rejected.ShouldNotContain(Password);
    }

    [Fact]
    public void A_connection_failure_matches()
    {
        DatabaseConnectionFailure.Matches(_refused).ShouldBeTrue();
    }

    [Theory]
    [InlineData(PostgresErrorCodes.InvalidPassword)]
    [InlineData(PostgresErrorCodes.InvalidAuthorizationSpecification)]
    public void A_rejected_login_matches(string sqlState)
    {
        DatabaseConnectionFailure.Matches(PostgresError(sqlState)).ShouldBeTrue();
    }

    [Theory]
    [InlineData(PostgresErrorCodes.UniqueViolation)]
    [InlineData(PostgresErrorCodes.UndefinedTable)]
    public void Any_other_database_error_does_not_match_so_it_propagates_unchanged(string sqlState)
    {
        DatabaseConnectionFailure.Matches(PostgresError(sqlState)).ShouldBeFalse();
    }

    private static PostgresException PostgresError(string sqlState) =>
        new("The server said no.", "ERROR", "ERROR", sqlState);
}
