namespace PlanForge.Application.Models.Integrations;

/// <summary>The tools one agent may call on a server.</summary>
public sealed record AgentToolGrantItem(string AgentName, string AgentDisplayName, IReadOnlyList<string> Tools);
