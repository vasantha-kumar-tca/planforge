using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Blueprint;

namespace PlanForge.Agents.Tests.Blueprint;

public sealed class OriginTagPolicyTests
{
    private static readonly TechEvidence _mandated = new("PDF", TechnologyStance.Mandated, "Reports are PDF.", []);
    private static readonly TechEvidence _preferred = new("PDF", TechnologyStance.Preferred, "Reports are PDF.", []);

    [Fact]
    public void A_skill_the_pool_holds_is_pool_aligned_when_the_pool_is_preferred()
    {
        OriginTagPolicy.Derive(documentTechnology: null, poolHolderCount: 2, BlueprintStrategy.PreferPoolSkills).ShouldBe(OriginTag.PoolAligned);
    }

    [Fact]
    public void A_skill_nobody_holds_is_recommended_when_the_pool_is_preferred()
    {
        OriginTagPolicy.Derive(documentTechnology: null, poolHolderCount: 0, BlueprintStrategy.PreferPoolSkills).ShouldBe(OriginTag.Recommended);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void No_choice_is_pool_aligned_when_the_best_technical_fit_is_asked_for(int holders)
    {
        OriginTagPolicy.Derive(documentTechnology: null, holders, BlueprintStrategy.BestTechnicalFit).ShouldBe(OriginTag.Recommended);
    }

    [Theory]
    [InlineData(BlueprintStrategy.PreferPoolSkills)]
    [InlineData(BlueprintStrategy.BestTechnicalFit)]
    public void A_technology_of_the_documents_keeps_its_stance_whatever_the_strategy(BlueprintStrategy strategy)
    {
        OriginTagPolicy.Derive(_mandated, poolHolderCount: 1, strategy).ShouldBe(OriginTag.Mandated);
        OriginTagPolicy.Derive(_preferred, poolHolderCount: 1, strategy).ShouldBe(OriginTag.Preferred);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void A_skill_nobody_holds_is_a_potential_gap_whatever_the_strategy(int holders, bool expected)
    {
        OriginTagPolicy.IsPotentialGap(holders).ShouldBe(expected);
    }
}
