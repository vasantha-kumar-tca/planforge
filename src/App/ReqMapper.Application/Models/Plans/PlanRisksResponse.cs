namespace ReqMapper.Application.Models.Plans;

/// <summary>
/// The gaps and risks of a whole plan version, never filtered. The findings are worked out by C# every time the
/// version is read; <paramref name="ReviewStatus"/> says whether the reviewer's explanations and Hire or Upskill
/// recommendations are stored yet (<see cref="PlanRisksStatus"/>).
/// </summary>
public sealed record PlanRisksResponse(
    Guid VersionId,
    string ReviewStatus,
    RiskPolicyResponse Policy,
    RiskSummaryResponse Summary,
    IReadOnlyList<UnassignableRiskResponse> Unassignable,
    IReadOnlyList<OverloadedRiskResponse> Overloaded,
    IReadOnlyList<BusFactorRiskResponse> BusFactor,
    IReadOnlyList<BottleneckRiskResponse> Bottlenecks);
