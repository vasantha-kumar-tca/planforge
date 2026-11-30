using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ReqMapper.Api.IntegrationTests;

public sealed class HealthEndpointTests(ReqMapperApiFactory factory)
    : IClassFixture<ReqMapperApiFactory>
{
    [Fact]
    public async Task Health_endpoint_reports_healthy()
    {
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe("Healthy");
    }

    [Fact]
    public async Task Live_endpoint_reports_healthy()
    {
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync(new Uri("/health/live", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe("Healthy");
    }

    [Fact]
    public async Task Live_endpoint_ignores_a_failing_check_that_fails_the_full_report()
    {
        using WebApplicationFactory<Program> failingCheckHost = factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddHealthChecks()
                .AddCheck("always-unhealthy", () => HealthCheckResult.Unhealthy("down"))));
        using HttpClient client = failingCheckHost.CreateClient();

        HttpResponseMessage live = await client.GetAsync(new Uri("/health/live", UriKind.Relative), TestContext.Current.CancellationToken);
        HttpResponseMessage full = await client.GetAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);

        live.StatusCode.ShouldBe(HttpStatusCode.OK);
        full.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
    }
}
