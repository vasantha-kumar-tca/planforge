using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using PlanForge.Testing.Database;

namespace PlanForge.Api.IntegrationTests;

/// <summary>
/// Hosts the real API on its own throwaway database. The connection string is added as the last
/// configuration source, so it wins over appsettings and over a developer's
/// <c>Persistence__ConnectionString</c> environment variable: a test run never touches the dev database.
/// </summary>
public sealed class PlanForgeApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string TestEnvironment = "Testing";

    private readonly string _dataFolder = Path.Combine(Path.GetTempPath(), $"planforge_test_{Guid.NewGuid():N}");

    private TestDatabase? _database;

    /// <summary>Where this host keeps uploaded files: <c>&lt;data folder&gt;/documents/&lt;documentId&gt;</c>.</summary>
    public string DocumentsFolder => Path.Combine(_dataFolder, "documents");

    /// <summary>The throwaway database of this host, for tests that need to arrange stored state before a host starts.</summary>
    public string ConnectionString =>
        (_database ?? throw new InvalidOperationException("The test database is created in InitializeAsync.")).ConnectionString;

    public async ValueTask InitializeAsync() =>
        _database = await TestDatabase.CreateAsync(TestContext.Current.CancellationToken);

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (Directory.Exists(_dataFolder))
        {
            Directory.Delete(_dataFolder, recursive: true);
        }

        if (_database is not null)
        {
            await _database.DisposeAsync();
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        string connectionString = _database?.ConnectionString
            ?? throw new InvalidOperationException("The test database is created in InitializeAsync, before the host starts.");

        // Not "Development": that environment loads the developer's user secrets, which may hold real LLM
        // endpoints and keys. An Llm__Endpoints__LiteLlm__ApiKey environment variable would still switch the
        // LLM on, so the key is blanked here; LlmTestHost.With runs later and may set its own test key.
        // The one Development setting the tests need, the sample team, is set explicitly.
        builder.UseEnvironment(TestEnvironment);
        builder.UseSetting("Llm:Endpoints:LiteLlm:ApiKey", string.Empty);
        builder.UseSetting("Persistence:SeedSampleTeam", "true");
        builder.UseSetting("Ingestion:DataFolder", _dataFolder);

        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Persistence:ConnectionString"] = connectionString,
            }));
    }
}
