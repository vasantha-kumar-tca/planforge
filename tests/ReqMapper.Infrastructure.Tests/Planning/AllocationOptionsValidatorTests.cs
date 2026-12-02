using Microsoft.Extensions.Options;
using ReqMapper.Infrastructure.Planning;

namespace ReqMapper.Infrastructure.Tests.Planning;

public sealed class AllocationOptionsValidatorTests
{
    private readonly AllocationOptionsValidator _validator = new();

    [Theory]
    [InlineData(0.01)]
    [InlineData(0.8)]
    [InlineData(1)]
    public void A_ceiling_above_zero_and_up_to_one_is_accepted(double ceiling)
    {
        Validate(ceiling, 4, 400).Succeeded.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.1)]
    [InlineData(1.01)]
    public void A_ceiling_outside_zero_to_one_is_rejected_and_the_message_names_the_setting(double ceiling)
    {
        ValidateOptionsResult result = Validate(ceiling, 4, 400);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("Planning:Allocation:CapacityCeiling");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-4)]
    public void A_split_of_zero_or_less_is_rejected(double split)
    {
        ValidateOptionsResult result = Validate(0.8, split, 400);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("Planning:Allocation:MinimumSplitHours");
    }

    [Fact]
    public void A_maximum_of_exactly_two_splits_is_rejected()
    {
        ValidateOptionsResult result = Validate(0.8, 4, 8);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("Planning:Allocation:MaxTaskHours");
    }

    [Fact]
    public void A_maximum_just_above_two_splits_is_accepted()
    {
        Validate(0.8, 4, 8.01).Succeeded.ShouldBeTrue();
    }

    [Fact]
    public void Every_problem_is_reported_at_once()
    {
        ValidateOptionsResult result = Validate(2, 0, 400);

        result.Failures.ShouldNotBeNull().Count().ShouldBe(2);
    }

    private ValidateOptionsResult Validate(double ceiling, double split, double maximum) => _validator.Validate(
        name: null,
        new AllocationOptions { CapacityCeiling = (decimal)ceiling, MinimumSplitHours = (decimal)split, MaxTaskHours = (decimal)maximum });
}
