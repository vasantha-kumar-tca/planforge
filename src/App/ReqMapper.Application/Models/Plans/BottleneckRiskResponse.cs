using ReqMapper.Application.Models.Planning;

namespace ReqMapper.Application.Models.Plans;

/// <summary>A task many others wait for, whose people are few or overloaded. <paramref name="Cause"/> is "SingleQualifiedMember" or "OverloadedAssignee".</summary>
public sealed record BottleneckRiskResponse(
    string FindingId,
    string TaskId,
    string TaskTitle,
    int DependantCount,
    IReadOnlyList<string> DependantTaskIds,
    string Cause,
    IReadOnlyList<RiskMemberResponse> Members,
    string? Narrative,
    IReadOnlyList<ExternalReferenceResponse> References);
