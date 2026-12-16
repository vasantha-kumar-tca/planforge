using PlanForge.Application.Models.Planning;

namespace PlanForge.Application.Models.Plans;

/// <summary>A skill that only one member holds at the level the tasks need, with the tasks that depend on them.</summary>
public sealed record BusFactorRiskResponse(
    string FindingId,
    string SkillName,
    Guid MemberId,
    string? MemberName,
    IReadOnlyList<RiskTaskResponse> Tasks,
    string? Narrative,
    IReadOnlyList<ExternalReferenceResponse> References);
