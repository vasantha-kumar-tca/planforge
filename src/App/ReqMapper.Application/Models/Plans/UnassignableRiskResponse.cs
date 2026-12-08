using ReqMapper.Application.Models.Planning;

namespace ReqMapper.Application.Models.Plans;

/// <summary>
/// A task nobody can take. <paramref name="Recommendation"/> is "Hire" or "Upskill" from the stored review, or null
/// when there is none yet or the task is unassigned because of a pin. <paramref name="NearestMember"/> is set only for Upskill.
/// </summary>
public sealed record UnassignableRiskResponse(
    string FindingId,
    string TaskId,
    string TaskTitle,
    string SkillName,
    int MinimumProficiency,
    string UnassignedReason,
    string? Recommendation,
    NearestMemberResponse? NearestMember,
    string? Narrative,
    IReadOnlyList<ExternalReferenceResponse> References);
