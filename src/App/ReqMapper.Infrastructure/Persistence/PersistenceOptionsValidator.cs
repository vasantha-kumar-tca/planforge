using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Options;
using Npgsql;

namespace ReqMapper.Infrastructure.Persistence;

/// <summary>Checks the connection string is usable. No message ever repeats its value: it holds a password.</summary>
public sealed class PersistenceOptionsValidator : IValidateOptions<PersistenceOptions>
{
    private const string Setting = $"{PersistenceOptions.SectionName}:{nameof(PersistenceOptions.ConnectionString)}";

    public ValidateOptionsResult Validate(string? name, PersistenceOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (string.IsNullOrWhiteSpace(options.ConnectionString))
        {
            return ValidateOptionsResult.Fail(
                $"{Setting} is required. Set it with dotnet user-secrets or the Persistence__ConnectionString "
                + "environment variable; Development uses appsettings.Development.json and compose.yaml.");
        }

        if (!TryParse(options.ConnectionString, out NpgsqlConnectionStringBuilder? builder))
        {
            return ValidateOptionsResult.Fail($"{Setting} is not a valid Npgsql connection string.");
        }

        List<string> failures = [];
        if (string.IsNullOrWhiteSpace(builder.Host))
        {
            failures.Add($"{Setting} must name a Host.");
        }

        if (string.IsNullOrWhiteSpace(builder.Database))
        {
            failures.Add($"{Setting} must name a Database.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static bool TryParse(string connectionString, [NotNullWhen(true)] out NpgsqlConnectionStringBuilder? builder)
    {
        try
        {
            builder = new NpgsqlConnectionStringBuilder(connectionString);
            return true;
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException)
        {
            builder = null;
            return false;
        }
    }
}
