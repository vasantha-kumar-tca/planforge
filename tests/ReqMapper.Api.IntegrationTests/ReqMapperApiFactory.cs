using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ReqMapper.Application.Integrations;
using ReqMapper.Testing.Database;

namespace ReqMapper.Api.IntegrationTests;

/// <summary>
/// Hosts the real API on its own throwaway database. The connection string is added as the last
/// configuration source, so it wins over appsettings and over a developer's
/// <c>Persistence__ConnectionString</c> environment variable: a test run never touches the dev database.
/// </summary>
public sealed class ReqMapperApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private TestDatabase? _database;

    public async ValueTask InitializeAsync() =>
        _database = await TestDatabase.CreateAsync(TestContext.Current.CancellationToken);

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (_database is not null)
        {
            await _database.DisposeAsync();
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        string connectionString = _database?.ConnectionString
            ?? throw new InvalidOperationException("The test database is created in InitializeAsync, before the host starts.");

        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Persistence:ConnectionString"] = connectionString,
            }));

        // Step 8 (the LLM provider) registers the real ILlmEndpointStatusReader. Until then the handler
        // that needs it would fail the host's service validation. Remove this when step 8 lands.
        builder.ConfigureTestServices(services =>
        {
            ILlmEndpointStatusReader reader = Substitute.For<ILlmEndpointStatusReader>();
            reader.Read().Returns(new LlmProbeSnapshot(LlmProbeState.NotConfigured, []));
            services.AddSingleton(reader);
        });
    }
}
