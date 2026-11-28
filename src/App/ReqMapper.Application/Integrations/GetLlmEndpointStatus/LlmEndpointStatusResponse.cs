namespace ReqMapper.Application.Integrations.GetLlmEndpointStatus;

/// <summary>The probe state and the endpoints it checked, ordered by name.</summary>
public sealed record LlmEndpointStatusResponse(LlmProbeState Probe, IReadOnlyList<LlmEndpointStatusItem> Endpoints);
