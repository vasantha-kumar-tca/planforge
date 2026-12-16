using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PlanForge.Application.Contracts.Models.Integrations;
using PlanForge.Application.Contracts.Services.Integrations;

namespace PlanForge.Api.IntegrationTests.Integrations;

public sealed class ExternalToolsStatusEndpointTests(PlanForgeApiFactory factory) : IClassFixture<PlanForgeApiFactory>
{
    private const string SecretKey = "learn-secret-key-value";
    private const string SecretHeader = "X-Learn-Secret-Header";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task With_no_server_configured_the_status_is_not_configured_with_an_empty_list()
    {
        using WebApplicationFactory<Program> host = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddSingleton<IExternalToolsStatusReader>(new FixedReader(new ExternalToolsSnapshot(ExternalToolsProbeState.NotConfigured, [])))));
        using HttpClient client = host.CreateClient();

        HttpResponseMessage response = await client.GetAsync(new Uri("/api/integrations/external-tools", UriKind.Relative), Cancellation);
        JsonElement status = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        status.GetProperty("probe").GetString().ShouldBe("NotConfigured");
        status.GetProperty("servers").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task A_configured_server_is_reported_with_its_host_and_never_with_its_key_header_or_address_path()
    {
        using WebApplicationFactory<Program> host = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ExternalTools:Servers:Learn:Url"] = "https://learn.example.test/api/mcp?token=abc",
                ["ExternalTools:Servers:Learn:ApiKeyHeader"] = SecretHeader,
                ["ExternalTools:Servers:Learn:ApiKey"] = SecretKey,
                ["ExternalTools:Servers:Learn:AllowedUrlHosts:0"] = "learn.example.test",
                ["ExternalTools:Servers:Learn:Agents:SolutionArchitect:0"] = "microsoft_docs_search",
            })));
        using HttpClient client = host.CreateClient();

        HttpResponseMessage response = await client.GetAsync(new Uri("/api/integrations/external-tools", UriKind.Relative), Cancellation);
        string body = await response.Content.ReadAsStringAsync(Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.ShouldContain("learn.example.test");
        body.ShouldNotContain(SecretKey);
        body.ShouldNotContain(SecretHeader);
        body.ShouldNotContain("token=abc");
        body.ShouldNotContain("/api/mcp");
        body.ShouldNotContain("?");
    }

    private sealed class FixedReader(ExternalToolsSnapshot snapshot) : IExternalToolsStatusReader
    {
        public ExternalToolsSnapshot Read() => snapshot;
    }
}
