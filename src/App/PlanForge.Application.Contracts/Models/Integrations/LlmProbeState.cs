namespace PlanForge.Application.Contracts.Models.Integrations;

/// <summary>Where the one-time startup probe stands.</summary>
public enum LlmProbeState
{
    NotConfigured,
    Running,
    Completed,
}
