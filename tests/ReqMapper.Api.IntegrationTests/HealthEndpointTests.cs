using System.Net;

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
}
