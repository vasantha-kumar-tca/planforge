namespace ReqMapper.Application.Models.Planning;

/// <summary>What the requirements analysis found. Every capability and technology cites evidence by ID.</summary>
public sealed record RequirementsDigestResponse(
    IReadOnlyList<CapabilityResponse> Capabilities,
    IReadOnlyList<TechnologyResponse> Technologies,
    IReadOnlyList<EvidenceResponse> Evidence,
    int ChunksAnalysed);
