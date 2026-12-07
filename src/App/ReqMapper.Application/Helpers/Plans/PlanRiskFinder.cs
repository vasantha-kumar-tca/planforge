using ReqMapper.Agents.Abstractions.Risk;
using ReqMapper.Application.Contracts.Models.Plans;

namespace ReqMapper.Application.Helpers.Plans;

/// <summary>
/// Works out the gaps and risks of a plan version from its stored content, with the thresholds that version was made
/// with. A version made before the risk review stored no thresholds, so it uses the configured ones. The analyzer is
/// pure, so this runs on every read and an edit's new version always has fresh findings (ADR 0042).
/// </summary>
public sealed class PlanRiskFinder(IPlanRiskAnalyzer analyzer, RiskPolicy configuredPolicy)
{
    /// <summary>The thresholds of <paramref name="content"/>: the ones it carries, else the configured ones.</summary>
    public RiskPolicy PolicyOf(PlanContent content)
    {
        ArgumentNullException.ThrowIfNull(content);

        return content.RiskPolicy ?? configuredPolicy;
    }

    /// <summary><paramref name="content"/> with its thresholds frozen, so later configuration changes do not move its findings.</summary>
    public PlanContent WithPolicy(PlanContent content)
    {
        ArgumentNullException.ThrowIfNull(content);

        return content with { RiskPolicy = PolicyOf(content) };
    }

    /// <summary>The findings of <paramref name="content"/>.</summary>
    public RiskFindings Find(PlanContent content)
    {
        ArgumentNullException.ThrowIfNull(content);

        return analyzer.Analyse(new RiskAnalysisRequest(content.ToAllocationRequest(), content.Allocation, PolicyOf(content)));
    }

    /// <summary>What the reviewer is asked: the plan, its allocation input and <paramref name="findings"/>.</summary>
    public static RiskReviewRequest ReviewRequestFor(PlanContent content, RiskFindings findings)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(findings);

        return new RiskReviewRequest(content.Epics, content.Stories, content.ToAllocationRequest(), findings);
    }
}
