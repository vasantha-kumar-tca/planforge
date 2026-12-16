namespace PlanForge.Application.Models.WhatIf;

/// <summary>One person the name could mean. <paramref name="OnPlan"/> is false for a pool member the plan does not use yet.</summary>
public sealed record WhatIfQuestionOptionResponse(Guid MemberId, string Name, decimal WeeklyHours, IReadOnlyList<string> Skills, bool OnPlan);
