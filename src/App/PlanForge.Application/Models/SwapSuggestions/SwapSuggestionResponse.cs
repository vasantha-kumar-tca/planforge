namespace PlanForge.Application.Models.SwapSuggestions;

/// <summary>One alternative technology; <paramref name="PoolHolderCount"/> is counted by C#, never by the model.</summary>
public sealed record SwapSuggestionResponse(string Technology, string SkillName, string Reason, int PoolHolderCount);
