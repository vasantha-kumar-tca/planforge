namespace ReqMapper.Application.Contracts.Models.Integrations;

/// <summary>The probe state and one result per configured endpoint.</summary>
public sealed record LlmProbeSnapshot(LlmProbeState State, IReadOnlyList<LlmEndpointProbeResult> Endpoints);
