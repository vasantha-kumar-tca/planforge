namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>The requirements analysis finished.</summary>
/// <param name="Digest">What it found.</param>
public sealed record RequirementsAnalysed(RequirementsDigest Digest) : PlanningUpdate;
