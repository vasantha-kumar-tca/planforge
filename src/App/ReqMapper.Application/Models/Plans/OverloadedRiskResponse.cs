using ReqMapper.Application.Models.Planning;

namespace ReqMapper.Application.Models.Plans;

/// <summary>A member whose assigned hours reach the overload threshold. <paramref name="UtilisationPercent"/> is null when they have no available hours.</summary>
public sealed record OverloadedRiskResponse(
    string FindingId,
    Guid MemberId,
    string? MemberName,
    decimal AssignedHours,
    decimal AvailableHours,
    decimal? UtilisationPercent,
    string? Narrative,
    IReadOnlyList<ExternalReferenceResponse> References);
