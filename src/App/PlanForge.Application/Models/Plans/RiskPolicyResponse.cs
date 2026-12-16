namespace PlanForge.Application.Models.Plans;

/// <summary>The thresholds the findings of a plan version were worked out with.</summary>
public sealed record RiskPolicyResponse(decimal OverloadThresholdPercent, int BottleneckMinimumDependants);
