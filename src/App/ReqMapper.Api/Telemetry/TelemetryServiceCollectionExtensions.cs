using Microsoft.Extensions.Options;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace ReqMapper.Api.Telemetry;

/// <summary>
/// Turns on trace and log export (ADR 0048, ADR 0052). Libraries only emit spans through the BCL <c>ActivitySource</c>; this is the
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
            services.AddLogging(logging => logging.AddExportedLogLevels());
            services.AddOpenTelemetry()
                .ConfigureResource(resource => resource.AddService(ServiceName))
                .WithTracing(tracing => tracing
                    .SetSampler(new AlwaysOnSampler())
                    .AddSource(SourcePattern)
                    .AddOtlpExporter(exporter => ExportTo(exporter, endpoint)))
                .WithLogging(
                    logging => logging
                        .AddProcessor(new ExportedLogRecordRedactor())
                        .AddOtlpExporter(exporter => ExportTo(exporter, endpoint)),
                    options =>
                    {
                        options.IncludeFormattedMessage = true;
                        options.IncludeScopes = false;
                    });
        }

        return services;
    }

    private static void ExportTo(OtlpExporterOptions exporter, Uri endpoint)
    {
        exporter.Endpoint = endpoint;
        exporter.Protocol = OtlpExportProtocol.Grpc;
    }
}
