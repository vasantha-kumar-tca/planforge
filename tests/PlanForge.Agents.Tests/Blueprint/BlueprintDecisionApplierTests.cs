using PlanForge.Agents.Abstractions.ExternalTools;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Blueprint;
using PlanForge.Agents.Tests.TestData;
using PlanForge.Agents.Tests.TestDoubles;

namespace PlanForge.Agents.Tests.Blueprint;

public sealed class BlueprintDecisionApplierTests
{
    private static readonly PoolSkillIndex _pool = new(
        PoolBuilder.DemoTeam.Snapshot, [PoolBuilder.DemoTeam.DotNetFamily], new UpperCaseSkillNameNormaliser());

    private static readonly TechBlueprint _proposed = new(
        [Choice("Hosting", "Azure App Service", OriginTag.Mandated), Choice("Database", "PostgreSQL", OriginTag.PoolAligned)]);

    private static TechChoice Choice(string layer, string technology, OriginTag origin) =>
        new(layer, technology, technology, PoolBuilder.Key(technology), origin, 1, false, "Why.", [], Replaces: null);

    private static DecisionOutcome Apply(params ChoiceSwap[] swaps) =>
        BlueprintDecisionApplier.Apply(_proposed, new BlueprintDecision(swaps), _pool);

    [Fact]
    public void A_decision_without_swaps_approves_the_blueprint_as_proposed()
    {
        Apply().Blueprint.ShouldNotBeNull().Choices.ShouldBe(_proposed.Choices);
    }


    [Fact]
    public void An_approved_blueprint_keeps_the_external_tool_usage_of_the_proposal()
    {
        ExternalToolUsage usage = new("SolutionArchitect", [new ExternalSourceUsage("MicrosoftLearn", 2, 0, 0, false)]);
        TechBlueprint proposed = new(_proposed.Choices) { ExternalTools = usage };

        BlueprintDecisionApplier.Apply(proposed, new BlueprintDecision([new ChoiceSwap("Database", "SQL Server", "SQL Server", false)]), _pool)
            .Blueprint.ShouldNotBeNull().ExternalTools.ShouldBe(usage);
    }
    [Fact]
    public void A_swap_of_an_open_choice_is_recounted_retagged_and_remembers_what_it_replaced()
    {
        TechChoice swapped = Apply(new ChoiceSwap("Database", "SQL Server", "SQL Server", false)).Blueprint.ShouldNotBeNull().Choices[1];

        swapped.Origin.ShouldBe(OriginTag.PoolAligned);
        swapped.PoolHolderCount.ShouldBe(1);
        swapped.PotentialGap.ShouldBeFalse();
        swapped.Evidence.ShouldBeEmpty();
        swapped.Rationale.ShouldBe(BlueprintDecisionApplier.UserRationale);
        swapped.Replaces.ShouldBe(new ReplacedChoice("PostgreSQL", OriginTag.PoolAligned, false));
    }

    [Fact]
    public void A_swapped_choice_does_not_keep_the_references_of_the_choice_it_replaced()
    {
        ExternalReference cited = new("MicrosoftLearn", "Docs", new Uri("https://learn.microsoft.com/dotnet"));
        TechBlueprint proposed = new([Choice("Database", "PostgreSQL", OriginTag.PoolAligned) with { ExternalReferences = [cited] }]);

        TechChoice swapped = BlueprintDecisionApplier.Apply(proposed, new BlueprintDecision([new ChoiceSwap("Database", "SQL Server", "SQL Server", false)]), _pool)
            .Blueprint.ShouldNotBeNull().Choices.ShouldHaveSingleItem();

        swapped.ExternalReferences.ShouldBeEmpty();
    }

    [Fact]
    public void A_swap_to_a_skill_nobody_holds_is_recommended_and_a_potential_gap()
    {
        TechChoice swapped = Apply(new ChoiceSwap("Database", "Oracle", "Oracle", false)).Blueprint.ShouldNotBeNull().Choices[1];

        swapped.Origin.ShouldBe(OriginTag.Recommended);
        swapped.PotentialGap.ShouldBeTrue();
    }

    [Fact]
    public void A_mandated_swap_without_confirmation_is_rejected()
    {
        DecisionOutcome outcome = Apply(new ChoiceSwap("Hosting", "AWS", "AWS", false));

        outcome.IsApplied.ShouldBeFalse();
        outcome.Problem.ShouldNotBeNull().ShouldContain("confirmation");
    }

    [Fact]
    public void A_confirmed_mandated_swap_is_applied_and_remembers_the_mandated_origin()
    {
        TechChoice swapped = Apply(new ChoiceSwap("Hosting", "AWS", "AWS", true)).Blueprint.ShouldNotBeNull().Choices[0];

        swapped.Origin.ShouldBe(OriginTag.Recommended);
        swapped.Replaces.ShouldBe(new ReplacedChoice("Azure App Service", OriginTag.Mandated, true));
    }

    [Fact]
    public void A_swap_for_a_layer_the_blueprint_does_not_have_is_rejected()
    {
        Apply(new ChoiceSwap("Messaging", "Kafka", "Kafka", false)).IsApplied.ShouldBeFalse();
    }

    [Fact]
    public void Two_swaps_for_one_layer_are_rejected()
    {
        Apply(new ChoiceSwap("Database", "A", "A", false), new ChoiceSwap("database", "B", "B", false)).IsApplied.ShouldBeFalse();
    }

    [Theory]
    [InlineData("", "Skill")]
    [InlineData("Tech", " ")]
    public void A_swap_with_an_empty_name_is_rejected(string technology, string skill)
    {
        Apply(new ChoiceSwap("Database", technology, skill, false)).IsApplied.ShouldBeFalse();
    }
}
