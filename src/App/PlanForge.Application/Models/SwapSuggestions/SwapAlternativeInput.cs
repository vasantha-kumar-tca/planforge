namespace PlanForge.Application.Models.SwapSuggestions;

/// <summary>An alternative from an earlier turn, replayed as context only.</summary>
public sealed record SwapAlternativeInput(string Technology, string SkillName, string Reason);
