using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Allocation;
using static ReqMapper.Agents.Tests.TestData.AllocationBuilder;

namespace ReqMapper.Agents.Tests.Allocation;

public sealed class AvailableHoursCalculatorTests
{
    private static MemberAvailability Member(decimal weekly, decimal leave) => new(Id(1), [], weekly, leave);

    [Fact]
    public void Forty_hours_for_eight_weeks_at_a_ceiling_of_eighty_percent_is_256_hours()
    {
        AvailableHoursCalculator.Calculate(Member(40m, 0m), 8, 0.8m).ShouldBe(256m);
    }

    [Fact]
    public void Leave_is_taken_off_before_the_ceiling_applies()
    {
        AvailableHoursCalculator.Calculate(Member(40m, 40m), 8, 0.8m).ShouldBe(224m);
    }

    [Fact]
    public void A_ceiling_of_one_makes_every_hour_available()
    {
        AvailableHoursCalculator.Calculate(Member(40m, 0m), 2, 1m).ShouldBe(80m);
    }

    [Fact]
    public void A_member_with_no_weekly_capacity_has_no_available_hours()
    {
        AvailableHoursCalculator.Calculate(Member(0m, 0m), 8, 0.8m).ShouldBe(0m);
    }

    [Fact]
    public void Leave_equal_to_all_hours_leaves_nothing()
    {
        AvailableHoursCalculator.Calculate(Member(40m, 320m), 8, 0.8m).ShouldBe(0m);
    }

    [Fact]
    public void Leave_beyond_all_hours_is_floored_at_zero_not_negative()
    {
        AvailableHoursCalculator.Calculate(Member(40m, 400m), 8, 0.8m).ShouldBe(0m);
    }

    [Fact]
    public void Fractional_hours_are_kept_exact()
    {
        AvailableHoursCalculator.Calculate(Member(37.5m, 2.5m), 3, 0.85m).ShouldBe(((37.5m * 3m) - 2.5m) * 0.85m);
    }
}
