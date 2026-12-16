namespace PlanForge.Api.Telemetry;

/// <summary>
/// Where the API sends traces, from configuration. Bound from <c>Telemetry</c>. Leave <see cref="OtlpEndpoint"/>
/// empty to export nothing: the app then runs with no tracing cost and no error (ADR 0048).
/// </summary>
internal sealed class TelemetryOptions
{
    public const string SectionName = "Telemetry";

    /// <summary>The OTLP/gRPC endpoint of the trace viewer, for example <c>http://127.0.0.1:4317</c>. Empty turns export off.</summary>
    public string? OtlpEndpoint { get; init; }

    /// <summary>The endpoint as a URI, or <see langword="null"/> when export is off.</summary>
    public Uri? Endpoint() =>
        string.IsNullOrWhiteSpace(OtlpEndpoint) ? null : Uri.TryCreate(OtlpEndpoint, UriKind.Absolute, out Uri? uri) ? uri : null;
}
