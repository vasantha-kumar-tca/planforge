namespace PlanForge.Agents.Abstractions.Presentation;

/// <summary>The allocation policy a plan version was built with, shown on the assumptions slide.</summary>
/// <param name="CapacityCeiling">The share of a member's hours that may be assigned.</param>
/// <param name="MinimumSplitHours">The smallest number of hours a split task part may have.</param>
/// <param name="MaxTaskHours">The largest number of hours a task may have.</param>
public sealed record DeckPolicy(decimal CapacityCeiling, decimal MinimumSplitHours, decimal MaxTaskHours);
