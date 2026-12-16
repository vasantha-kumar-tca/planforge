namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>Something the system must be able to do, as the documents describe it.</summary>
/// <param name="Name">A short name.</param>
/// <param name="Statement">What the documents ask for.</param>
/// <param name="EvidenceIds">The passages that back it. Never empty.</param>
public sealed record Capability(string Name, string Statement, IReadOnlyList<EvidenceId> EvidenceIds);
