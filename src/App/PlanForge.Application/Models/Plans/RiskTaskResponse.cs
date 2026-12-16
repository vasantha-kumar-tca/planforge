namespace PlanForge.Application.Models.Plans;

/// <summary>A task named by a finding.</summary>
public sealed record RiskTaskResponse(string TaskId, string TaskTitle);
