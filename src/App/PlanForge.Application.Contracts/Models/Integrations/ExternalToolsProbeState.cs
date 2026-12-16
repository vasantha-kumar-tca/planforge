namespace PlanForge.Application.Contracts.Models.Integrations;

/// <summary>Where the one-time startup probe of the external tool servers stands.</summary>
public enum ExternalToolsProbeState
{
    NotConfigured,
    Pending,
    Running,
    Completed,
}
