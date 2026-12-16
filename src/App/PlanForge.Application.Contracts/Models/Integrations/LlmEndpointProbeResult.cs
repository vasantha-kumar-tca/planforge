namespace PlanForge.Application.Contracts.Models.Integrations;

/// <summary>The probe outcome for one model profile, probed through its endpoint. It never carries a key, a URL or a response body.</summary>
public sealed record LlmEndpointProbeResult(
    string ProfileName,
    string EndpointName,
    string Model,
    LlmEndpointReachability Reachability,
    LlmProbeFailureKind? FailureKind,
    int? HttpStatusCode,
    DateTimeOffset? CheckedAt,
    TimeSpan? Duration);
