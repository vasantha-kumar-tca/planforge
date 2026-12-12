namespace ReqMapper.Application.Models.Planning;

public sealed record CapabilityResponse(string Name, string Statement, IReadOnlyList<int> EvidenceIds);
