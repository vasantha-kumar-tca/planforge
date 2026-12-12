namespace ReqMapper.Application.Models.Planning;

/// <summary>A technology the documents mention. <paramref name="Stance"/> is <c>Mandated</c> or <c>Preferred</c>.</summary>
public sealed record TechnologyResponse(string Technology, string Stance, string Statement, IReadOnlyList<int> EvidenceIds);
