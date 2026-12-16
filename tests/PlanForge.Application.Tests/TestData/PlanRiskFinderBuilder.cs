using PlanForge.Agents.Abstractions.Risk;
using PlanForge.Application.Helpers.Plans;

namespace PlanForge.Application.Tests.TestData;

/// <summary>
/// Builds the <see cref="PlanRiskFinder"/> the plan handlers share. The analyzer is a port, so it is a substitute that
/// finds nothing unless a test hands it findings; the real rules are tested in the agents library and end to end in the API tests.
/// </summary>
internal static class PlanRiskFinderBuilder
{
    public static readonly RiskPolicy Policy = new(95m, 3);

    public static readonly RiskFindings NoFindings = new([], [], [], []);

    public static IPlanRiskAnalyzer AnalyzerFinding(RiskFindings findings)
    {
        IPlanRiskAnalyzer analyzer = Substitute.For<IPlanRiskAnalyzer>();
        analyzer.Analyse(Arg.Any<RiskAnalysisRequest>()).Returns(findings);
        return analyzer;
    }

    public static PlanRiskFinder Create(IPlanRiskAnalyzer? analyzer = null, RiskPolicy? configuredPolicy = null) =>
        new(analyzer ?? AnalyzerFinding(NoFindings), configuredPolicy ?? Policy);
}
