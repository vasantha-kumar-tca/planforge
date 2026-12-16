using PlanForge.Application.Models.Planning;

namespace PlanForge.Application.Models.Plans;

/// <summary>
/// The gaps and risks of a whole plan version, never filtered. The findings are worked out by C# every time the
/// version is read; <paramref name="ReviewStatus"/> says whether the reviewer's explanations and Hire or Upskill
/// recommendations are stored yet (<see cref="PlanRisksStatus"/>). <paramref name="ExternalTools"/> says what the reviewer
/// did with external tools (null when nothing was recorded); <paramref name="CitedPages"/> lists each shown page once.
/// </summary>
public sealed record PlanRisksResponse(
    Guid VersionId,
    string ReviewStatus,
    RiskPolicyResponse Policy,
    RiskSummaryResponse Summary,
    IReadOnlyList<UnassignableRiskResponse> Unassignable,
    IReadOnlyList<OverloadedRiskResponse> Overloaded,
    IReadOnlyList<BusFactorRiskResponse> BusFactor,
    IReadOnlyList<BottleneckRiskResponse> Bottlenecks,
    ExternalToolUsageResponse? ExternalTools,
    IReadOnlyList<ExternalReferenceResponse> CitedPages);
