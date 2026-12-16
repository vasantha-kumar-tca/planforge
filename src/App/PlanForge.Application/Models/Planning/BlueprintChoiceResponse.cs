namespace PlanForge.Application.Models.Planning;

public sealed record BlueprintChoiceResponse(
    string Layer,
    string Technology,
    string SkillName,
    string Origin,
    int PoolHolderCount,
    bool PotentialGap,
    string Rationale,
    IReadOnlyList<BlueprintEvidenceResponse> Evidence,
    ReplacedChoiceResponse? Replaces,
    IReadOnlyList<ExternalReferenceResponse> References);
