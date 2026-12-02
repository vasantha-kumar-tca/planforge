namespace ReqMapper.Application.Models.Planning;

/// <summary>What the requirements analysis found. Every capability and technology cites evidence by ID.</summary>
public sealed record RequirementsDigestResponse(
    IReadOnlyList<CapabilityResponse> Capabilities,
    IReadOnlyList<TechnologyResponse> Technologies,
    IReadOnlyList<EvidenceResponse> Evidence,
    int ChunksAnalysed);

public sealed record CapabilityResponse(string Name, string Statement, IReadOnlyList<int> EvidenceIds);

/// <summary>A technology the documents mention. <paramref name="Stance"/> is <c>Mandated</c> or <c>Preferred</c>.</summary>
public sealed record TechnologyResponse(string Technology, string Stance, string Statement, IReadOnlyList<int> EvidenceIds);

/// <summary>A verified quote and where it is: the page or slide, and the headings above it.</summary>
public sealed record EvidenceResponse(
    int Id,
    string Quote,
    Guid DocumentId,
    string DocumentName,
    string? HeadingPath,
    int StartLine,
    int EndLine,
    int? PageNumber,
    int? SlideNumber);
