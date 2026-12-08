using Microsoft.Extensions.Options;
using OpenTelemetry.Exporter;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace ReqMapper.Api.Telemetry;

/// <summary>
/// Turns on trace export (ADR 0048). Libraries only emit spans through the BCL <c>ActivitySource</c>; this is the
/// one place that listens to them. With no endpoint configured nothing is registered, so there is no listener
/// and the spans cost nothing.
/// </summary>
internal static class TelemetryServiceCollectionExtensions
{
    private const string ServiceName = "reqmapper-api";

    /// <summary>Every source of this product: <c>ReqMapper.Agents</c>, <c>.Ingestion</c>, <c>.Jobs</c> and <c>.Llm</c>.</summary>
    private const string SourcePattern = "ReqMapper.*";

    public static IServiceCollection AddReqMapperTelemetry(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<TelemetryOptions>()
            .BindConfiguration(TelemetryOptions.SectionName)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<TelemetryOptions>, TelemetryOptionsValidator>();

        var options = configuration.GetSection(TelemetryOptions.SectionName).Get<TelemetryOptions>() ?? new TelemetryOptions();
        if (options.Endpoint() is { } endpoint)
        {
            services.AddOpenTelemetry()
                .ConfigureResource(resource => resource.AddService(ServiceName))
                .WithTracing(tracing => tracing
                    .AddSource(SourcePattern)
                    .AddOtlpExporter(exporter =>
                    {
                        exporter.Endpoint = endpoint;
                        exporter.Protocol = OtlpExportProtocol.Grpc;
                    }));
        }

        return services;
    }
}
