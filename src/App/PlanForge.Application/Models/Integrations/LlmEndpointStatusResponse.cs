using PlanForge.Application.Contracts.Models.Integrations;

namespace PlanForge.Application.Models.Integrations;

/// <summary>The probe state and the endpoints it checked, ordered by name.</summary>
public sealed record LlmEndpointStatusResponse(LlmProbeState Probe, IReadOnlyList<LlmEndpointStatusItem> Endpoints);
