using PlanForge.Application.Contracts.Models.Integrations;

namespace PlanForge.Application.Models.Integrations;

/// <summary>The probe state and the configured external tool servers, ordered by name. <c>NotConfigured</c> comes with no servers.</summary>
public sealed record ExternalToolsStatusResponse(ExternalToolsProbeState Probe, IReadOnlyList<ExternalToolServerStatusItem> Servers);
