namespace ReqMapper.Application.Models.Planning;

/// <summary>A verified quote behind a choice. <paramref name="Location"/> reads like "Page 2" or "Lines 4-9".</summary>
public sealed record BlueprintEvidenceResponse(string EvidenceId, string Quote, string DocumentName, string Location);
