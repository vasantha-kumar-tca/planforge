namespace ReqMapper.Application.Integrations;

/// <summary>The probe outcome for one endpoint. It never carries a key, a URL or a response body.</summary>
public sealed record LlmEndpointProbeResult(
    string EndpointName,
    string Model,
    LlmEndpointReachability Reachability,
    LlmProbeFailureKind? FailureKind,
    int? HttpStatusCode,
    DateTimeOffset? CheckedAt,
    TimeSpan? Duration);
