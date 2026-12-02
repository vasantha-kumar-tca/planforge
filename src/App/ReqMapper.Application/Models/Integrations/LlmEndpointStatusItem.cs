using ReqMapper.Application.Contracts.Models.Integrations;

namespace ReqMapper.Application.Models.Integrations;

/// <summary>One model profile and the endpoint it uses, as the client sees it. <c>Reason</c> is built from the failure kind, never from a response body.</summary>
public sealed record LlmEndpointStatusItem(
    string Profile,
    string Endpoint,
    string Model,
    LlmEndpointReachability Status,
    LlmProbeFailureKind? FailureKind,
    int? HttpStatusCode,
    string? Reason,
    DateTimeOffset? CheckedAt,
    int? DurationMilliseconds);
