namespace PlanForge.Application.Models.Planning;

/// <summary>What one agent did with external tools in its step: counted by C# from the calls, never read from model text.</summary>
public sealed record ExternalToolUsageResponse(string AgentName, string AgentDisplayName, IReadOnlyList<ExternalSourceUsageResponse> Sources);
