namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>A technology the documents mention, with how firmly and the passages that show it.</summary>
/// <param name="Technology">The technology's name.</param>
/// <param name="Stance">Whether the documents mandate or only prefer it.</param>
/// <param name="Statement">What the documents say about it.</param>
/// <param name="EvidenceIds">The passages that back it. Never empty.</param>
public sealed record TechEvidence(string Technology, TechnologyStance Stance, string Statement, IReadOnlyList<EvidenceId> EvidenceIds);
