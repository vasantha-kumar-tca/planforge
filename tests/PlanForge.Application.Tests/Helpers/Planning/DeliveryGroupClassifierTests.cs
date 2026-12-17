using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Helpers.Planning;

namespace PlanForge.Application.Tests.Helpers.Planning;

public sealed class DeliveryGroupClassifierTests
{
    private static TechChoice Choice(string layer) =>
        new(layer, $"{layer} tech", "Skill", "skill", OriginTag.Recommended, 0, false, "Why.", [], Replaces: null) { Kind = ContainerKind.Other };

    [Theory]
    [InlineData("Source control", "SourceAndCiCd")]
    [InlineData("CI/CD pipeline", "SourceAndCiCd")]
    [InlineData("Build tooling", "SourceAndCiCd")]
    [InlineData("Infrastructure as code", "SourceAndCiCd")]
    [InlineData("Release automation", "SourceAndCiCd")]
    [InlineData("Unit testing", "Testing")]
    [InlineData("Code quality", "Testing")]
    [InlineData("Hosting", "HostingAndOps")]
    [InlineData("Container registry", "HostingAndOps")]
    [InlineData("Monitoring", "HostingAndOps")]
    [InlineData("Observability", "HostingAndOps")]
    [InlineData("Feature flags", "HostingAndOps")]
    [InlineData("Configuration", "HostingAndOps")]
    [InlineData("Security scanning", "Security")]
    [InlineData("Secrets management", "Security")]
    [InlineData("Dependency updates", "Security")]
    [InlineData("Documentation", "OtherTooling")]
    [InlineData("API design", "OtherTooling")]
    public void A_layer_name_decides_the_group(string layer, string expected) =>
        DeliveryGroupClassifier.GroupOf(Choice(layer)).ToString().ShouldBe(expected);

    [Theory]
    [InlineData("Source control", "SourceAndCiCd")]
    [InlineData("CI/CD", "SourceAndCiCd")]
    [InlineData("Hosting", "HostingAndOps")]
    [InlineData("Container registry", "HostingAndOps")]
    [InlineData("Infrastructure as code", "SourceAndCiCd")]
    [InlineData("Unit testing", "Testing")]
    [InlineData("Frontend testing", "Testing")]
    [InlineData("End-to-end testing", "Testing")]
    [InlineData("Load testing", "Testing")]
    [InlineData("Observability", "HostingAndOps")]
    [InlineData("Logging", "HostingAndOps")]
    [InlineData("Monitoring and alerts", "HostingAndOps")]
    [InlineData("Code quality", "Testing")]
    [InlineData("Dependency updates", "Security")]
    [InlineData("Security scanning", "Security")]
    [InlineData("Secrets management", "Security")]
    [InlineData("Feature flags", "HostingAndOps")]
    [InlineData("API documentation", "OtherTooling")]
    [InlineData("Build tooling", "SourceAndCiCd")]
    [InlineData("Release management", "SourceAndCiCd")]
    public void The_twenty_delivery_layers_of_the_demo_blueprint_are_grouped(string layer, string expected) =>
        DeliveryGroupClassifier.GroupOf(Choice(layer)).ToString().ShouldBe(expected);

    [Theory]
    [InlineData("Resource planning")]
    [InlineData("Rebuild strategy")]
    public void A_keyword_inside_a_longer_word_does_not_match(string layer) =>
        DeliveryGroupClassifier.GroupOf(Choice(layer)).ToString().ShouldBe("OtherTooling");

    [Fact]
    public void The_first_matching_rule_wins_so_security_scanning_in_a_pipeline_is_security() =>
        DeliveryGroupClassifier.GroupOf(Choice("Pipeline security scan")).ToString().ShouldBe("Security");

    [Fact]
    public void The_match_ignores_case() =>
        DeliveryGroupClassifier.GroupOf(Choice("HOSTING")).ToString().ShouldBe("HostingAndOps");

    [Fact]
    public void A_missing_choice_is_rejected() =>
        Should.Throw<ArgumentNullException>(() => DeliveryGroupClassifier.GroupOf(null!));
}
