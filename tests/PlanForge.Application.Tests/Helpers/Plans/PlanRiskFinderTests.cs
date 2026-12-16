using PlanForge.Agents.Abstractions.Risk;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Tests.TestData;

namespace PlanForge.Application.Tests.Helpers.Plans;

public sealed class PlanRiskFinderTests
{
    private readonly PlanContent _content = PlanVersionBuilder.First().Content;

    [Fact]
    public void A_version_without_stored_thresholds_uses_the_configured_ones()
    {
        PlanRiskFinderBuilder.Create().PolicyOf(_content).ShouldBe(PlanRiskFinderBuilder.Policy);
    }

    [Fact]
    public void A_version_with_stored_thresholds_keeps_them_when_the_configuration_changes()
    {
        RiskPolicy frozen = new(80m, 5);
        PlanContent content = _content with { RiskPolicy = frozen };

        PlanRiskFinderBuilder.Create().PolicyOf(content).ShouldBe(frozen);
        PlanRiskFinderBuilder.Create().WithPolicy(content).RiskPolicy.ShouldBe(frozen);
    }

    [Fact]
    public void Freezing_a_version_without_thresholds_stores_the_configured_ones()
    {
        PlanRiskFinderBuilder.Create().WithPolicy(_content).RiskPolicy.ShouldBe(PlanRiskFinderBuilder.Policy);
    }

    [Fact]
    public void Findings_are_worked_out_from_the_content_allocation_and_its_thresholds()
    {
        IPlanRiskAnalyzer analyzer = PlanRiskFinderBuilder.AnalyzerFinding(PlanRiskFinderBuilder.NoFindings);

        PlanRiskFinderBuilder.Create(analyzer).Find(_content).ShouldBe(PlanRiskFinderBuilder.NoFindings);

        analyzer.Received(1).Analyse(Arg.Is<RiskAnalysisRequest>(request =>
            request.Allocation == _content.Allocation && request.Policy == PlanRiskFinderBuilder.Policy && request.Input.Tasks == _content.Tasks));
    }
}
