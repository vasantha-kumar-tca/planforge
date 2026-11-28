namespace ReqMapper.Application.Integrations.GetLlmEndpointStatus;

/// <summary>One endpoint as the client sees it. <c>Reason</c> is built from the failure kind, never from a response body.</summary>
public sealed record LlmEndpointStatusItem(
    string Name,
    string Model,
    LlmEndpointReachability Status,
    LlmProbeFailureKind? FailureKind,
    int? HttpStatusCode,
    string? Reason,
    DateTimeOffset? CheckedAt,
    int? DurationMilliseconds);
