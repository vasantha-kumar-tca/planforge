using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenTelemetry.Trace;
using static ReqMapper.Api.IntegrationTests.Projects.ProjectApiCalls;

namespace ReqMapper.Api.IntegrationTests.Telemetry;

/// <summary>Tracing is off unless an endpoint is configured, and a dashboard that is down never reaches the user (A4).</summary>
public sealed class TracingStartupTests(ReqMapperApiFactory factory) : IClassFixture<ReqMapperApiFactory>
{
    private const string UnreachableEndpoint = "http://127.0.0.1:1";

    [Fact]
    public void Without_an_endpoint_no_tracer_provider_is_registered()
    {
        factory.Services.GetService<TracerProvider>().ShouldBeNull();
    }

    [Fact]
    public void With_an_endpoint_a_tracer_provider_is_registered()
    {
        using WebApplicationFactory<Program> host = HostWithEndpoint(UnreachableEndpoint);

        host.Services.GetService<TracerProvider>().ShouldNotBeNull();
    }

    [Fact]
    public async Task An_endpoint_nobody_listens_on_does_not_stop_an_upload_from_becoming_ready()
    {
        using WebApplicationFactory<Program> host = HostWithEndpoint(UnreachableEndpoint);
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "Dashboard down");

        string documentId = await UploadAcceptedAsync(client, projectId, "spec.md", "# Billing\n\nInvoices are sent monthly.\n");
        IReadOnlyList<System.Text.Json.JsonElement> progress = await ReadProgressUntilClosedAsync(client, projectId, documentId);
        HttpResponseMessage health = await client.GetAsync(Route("/health"), Cancellation);

        progress[^1].GetProperty("status").GetString().ShouldBe("Ready");
        health.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public void A_malformed_endpoint_stops_the_host_at_startup_with_the_setting_named()
    {
        using WebApplicationFactory<Program> host = HostWithEndpoint("not a url");

        Exception error = Should.Throw<OptionsValidationException>(() => host.CreateClient());
        error.Message.ShouldContain("Telemetry:OtlpEndpoint");
    }

    private WebApplicationFactory<Program> HostWithEndpoint(string endpoint) =>
        factory.WithWebHostBuilder(builder => builder.UseSetting("Telemetry:OtlpEndpoint", endpoint));
}
