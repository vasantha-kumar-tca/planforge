namespace PlanForge.Agents.Abstractions.Presentation;

/// <summary>Work that nobody has the skill for, grouped by skill.</summary>
/// <param name="SkillName">The missing skill.</param>
/// <param name="TaskCount">The number of tasks that need it.</param>
/// <param name="Hours">The hours of those tasks.</param>
/// <param name="Recommendation">What the plan recommends, for example hiring or upskilling; empty when it recommends nothing.</param>
public sealed record DeckSkillGap(string SkillName, int TaskCount, decimal Hours, string Recommendation);
