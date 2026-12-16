namespace PlanForge.Application.Contracts.Models.Integrations;

/// <summary>The probe state and one entry per configured external tool server.</summary>
public sealed record ExternalToolsSnapshot(ExternalToolsProbeState State, IReadOnlyList<ExternalToolServerSnapshot> Servers);
