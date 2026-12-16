using Microsoft.Extensions.Options;
using PlanForge.Infrastructure.Planning;

namespace PlanForge.Infrastructure.Tests.Planning;

public sealed class PlanningPolicyOptionsValidatorTests
{
    private readonly PlanningPolicyOptionsValidator _validator = new();

    [Fact]
    public void The_defaults_are_forty_and_sixty_hours_and_are_valid()
    {
        var options = new PlanningPolicyOptions();

        options.DefaultWeeklyCapacityHours.ShouldBe(40m);
        options.MaximumWeeklyCapacityHours.ShouldBe(60m);
        _validator.Validate(name: null, options).Succeeded.ShouldBeTrue();
    }

    [Theory]
    [InlineData(40, 40)]
    [InlineData(0.5, 60)]
    [InlineData(168, 168)]
    [InlineData(37.5, 60)]
    [InlineData(37.25, 60.75)]
    public void Valid_policies_are_accepted(double defaultHours, double maximumHours)
    {
        ValidateOptionsResult result = Validate(defaultHours, maximumHours);

        result.Succeeded.ShouldBeTrue();
    }

    [Fact]
    public void A_default_above_the_maximum_is_rejected_and_the_message_names_both_settings()
    {
        ValidateOptionsResult result = Validate(70, 60);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldBe(
            "PlanningPolicy:DefaultWeeklyCapacityHours (70) must not exceed PlanningPolicy:MaximumWeeklyCapacityHours (60).");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_default_of_zero_or_less_is_rejected(double defaultHours)
    {
        ValidateOptionsResult result = Validate(defaultHours, 60);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("PlanningPolicy:DefaultWeeklyCapacityHours");
        result.FailureMessage.ShouldContain("must be more than 0");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void A_maximum_of_zero_or_less_is_rejected(double maximumHours)
    {
        ValidateOptionsResult result = Validate(10, maximumHours);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("PlanningPolicy:MaximumWeeklyCapacityHours");
        result.FailureMessage.ShouldContain("must be more than 0");
    }

    [Fact]
    public void A_maximum_above_the_hours_in_a_week_is_rejected()
    {
        ValidateOptionsResult result = Validate(40, 169);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("PlanningPolicy:MaximumWeeklyCapacityHours (169) must not exceed 168");
    }

    [Fact]
    public void A_default_with_three_decimals_is_rejected_and_the_message_names_the_setting()
    {
        ValidateOptionsResult result = Validate(37.125, 60);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldBe("PlanningPolicy:DefaultWeeklyCapacityHours (37.125) can have at most 2 decimal places.");
    }

    [Fact]
    public void A_maximum_with_three_decimals_is_rejected_and_the_message_names_the_setting()
    {
        ValidateOptionsResult result = Validate(40, 60.125);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldBe("PlanningPolicy:MaximumWeeklyCapacityHours (60.125) can have at most 2 decimal places.");
    }

    [Fact]
    public void Three_decimals_that_are_only_trailing_zeros_are_accepted()
    {
        var options = new PlanningPolicyOptions { DefaultWeeklyCapacityHours = 37.500m, MaximumWeeklyCapacityHours = 60m };

        _validator.Validate(name: null, options).Succeeded.ShouldBeTrue();
    }

    [Fact]
    public void Every_broken_rule_is_reported_together()
    {
        ValidateOptionsResult result = Validate(0, 0);

        result.Failures.ShouldNotBeNull();
        result.Failures.Count().ShouldBe(2);
    }

    [Fact]
    public void The_risk_thresholds_default_to_ninety_five_percent_and_three_dependants()
    {
        var options = new PlanningPolicyOptions();

        options.OverloadThresholdPercent.ShouldBe(95m);
        options.BottleneckMinimumDependants.ShouldBe(3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(100.1)]
    public void An_overload_threshold_outside_zero_to_one_hundred_is_rejected_and_the_message_names_the_setting(double percent)
    {
        ValidateOptionsResult result = _validator.Validate(name: null, new PlanningPolicyOptions { OverloadThresholdPercent = (decimal)percent });

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("OverloadThresholdPercent");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(95)]
    [InlineData(100)]
    public void An_overload_threshold_above_zero_and_up_to_one_hundred_is_accepted(double percent)
    {
        _validator.Validate(name: null, new PlanningPolicyOptions { OverloadThresholdPercent = (decimal)percent }).Succeeded.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_bottleneck_minimum_below_one_is_rejected_and_the_message_names_the_setting(int dependants)
    {
        ValidateOptionsResult result = _validator.Validate(name: null, new PlanningPolicyOptions { BottleneckMinimumDependants = dependants });

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("BottleneckMinimumDependants");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(50)]
    [InlineData(100)]
    public void A_maximum_years_of_experience_from_one_to_one_hundred_is_accepted(int years)
    {
        _validator.Validate(name: null, new PlanningPolicyOptions { MaximumYearsOfExperience = years }).Succeeded.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(101)]
    public void A_maximum_years_of_experience_outside_one_to_one_hundred_is_rejected_and_the_message_names_the_setting(int years)
    {
        ValidateOptionsResult result = _validator.Validate(name: null, new PlanningPolicyOptions { MaximumYearsOfExperience = years });

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldBe($"PlanningPolicy:MaximumYearsOfExperience ({years}) must be from 1 to 100.");
    }

    [Fact]
    public void The_default_maximum_years_of_experience_is_fifty()
    {
        new PlanningPolicyOptions().MaximumYearsOfExperience.ShouldBe(50);
    }

    private ValidateOptionsResult Validate(double defaultHours, double maximumHours) =>
        _validator.Validate(
            name: null,
            new PlanningPolicyOptions
            {
                DefaultWeeklyCapacityHours = (decimal)defaultHours,
                MaximumWeeklyCapacityHours = (decimal)maximumHours,
            });
}
