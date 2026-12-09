using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Logs;

namespace ReqMapper.Api.IntegrationTests.Telemetry;

/// <summary>Logs are exported only when an endpoint is configured, (ADR 0052).</summary>
public sealed class LogExportStartupTests(ReqMapperApiFactory factory) : IClassFixture<ReqMapperApiFactory>
{
    private const string UnreachableEndpoint = "http://127.0.0.1:1";

    [Fact]
    public void Without_an_endpoint_no_log_exporter_is_registered()
    {
        factory.Services.GetServices<ILoggerProvider>().OfType<OpenTelemetryLoggerProvider>().ShouldBeEmpty();
    }

    [Fact]
    public void With_an_endpoint_one_log_exporter_is_registered()
    {
        using WebApplicationFactory<Program> host = HostWith(builder => builder.UseSetting("Telemetry:OtlpEndpoint", UnreachableEndpoint));

        host.Services.GetServices<ILoggerProvider>().OfType<OpenTelemetryLoggerProvider>().ShouldHaveSingleItem();
    }

    private WebApplicationFactory<Program> HostWith(Action<Microsoft.AspNetCore.Hosting.IWebHostBuilder> configure) => factory.WithWebHostBuilder(configure);
}
