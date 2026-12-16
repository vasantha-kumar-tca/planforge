namespace PlanForge.Infrastructure.Persistence;

/// <summary>Database settings. Bound from <c>Persistence</c>.</summary>
public sealed class PersistenceOptions
{
    public const string SectionName = "Persistence";

    /// <summary>An Npgsql connection string. Development reads it from appsettings.Development.json; elsewhere it is a secret.</summary>
    public string ConnectionString { get; init; } = string.Empty;

    /// <summary>Whether a newly created database gets the sample team (D5). On in Development only.</summary>
    public bool SeedSampleTeam { get; init; }
}
