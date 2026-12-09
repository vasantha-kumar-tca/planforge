namespace ReqMapper.Agents.Abstractions.Presentation;

/// <summary>An overload, bus-factor or bottleneck finding.</summary>
/// <param name="Kind">The kind of finding: "Overloaded", "BusFactor" or "Bottleneck".</param>
/// <param name="Subject">What the finding is about: a member, a skill or a task.</param>
/// <param name="Recommendation">What the plan recommends; empty when it recommends nothing.</param>
public sealed record DeckRisk(string Kind, string Subject, string Recommendation);
