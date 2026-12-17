using PlanForge.Agents.ExternalTools;

namespace PlanForge.Agents.Tests.ExternalTools;

public sealed class ExternalCallBudgetTests
{
    private const int MaxChoices = 12;

    private static ExternalToolLimitsOptions Limits(int perChoice = 1, int ceiling = 15) =>
        new() { MaxCallsPerStep = 5, CallsPerExpectedChoice = perChoice, MaxCallsPerStepCeiling = ceiling };

    [Fact]
    public void With_no_expected_choices_the_budget_is_the_base()
    {
        ExternalCallBudget.For(Limits(), expectedChoices: 0, MaxChoices).ShouldBe(5);
    }

    [Theory]
    [InlineData(1, 6)]
    [InlineData(6, 11)]
    [InlineData(10, 15)]
    public void The_budget_grows_by_the_configured_calls_per_choice(int expectedChoices, int expected)
    {
        ExternalCallBudget.For(Limits(), expectedChoices, MaxChoices).ShouldBe(expected);
    }

    [Fact]
    public void The_budget_never_exceeds_the_ceiling()
    {
        ExternalCallBudget.For(Limits(), expectedChoices: 12, MaxChoices).ShouldBe(15);
    }

    [Fact]
    public void More_expected_choices_than_a_blueprint_may_have_do_not_raise_the_budget_further()
    {
        ExternalCallBudget.For(Limits(ceiling: 30), expectedChoices: 40, MaxChoices).ShouldBe(17);
    }

    [Fact]
    public void Zero_calls_per_choice_keeps_the_fixed_budget()
    {
        ExternalCallBudget.For(Limits(perChoice: 0), expectedChoices: 9, MaxChoices).ShouldBe(5);
    }

    [Fact]
    public void A_negative_expected_count_counts_as_none()
    {
        ExternalCallBudget.For(Limits(), expectedChoices: -3, MaxChoices).ShouldBe(5);
    }
}
