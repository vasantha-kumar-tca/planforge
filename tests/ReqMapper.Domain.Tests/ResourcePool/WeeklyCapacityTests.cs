using System.Globalization;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;
using ReqMapper.Domain.Tests.TestData;

namespace ReqMapper.Domain.Tests.ResourcePool;

public sealed class WeeklyCapacityTests
{
    [Theory]
    [InlineData("0.5")]
    [InlineData("37.5")]
    [InlineData("40")]
    [InlineData("60")]
    public void Hours_above_zero_up_to_the_maximum_are_accepted(string hours)
    {
        decimal value = decimal.Parse(hours, CultureInfo.InvariantCulture);

        Result<WeeklyCapacity> result = WeeklyCapacity.Create(value, TestPolicy.Standard);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Hours.ShouldBe(value);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("0")]
    [InlineData("60.01")]
    [InlineData("61")]
    public void Hours_of_zero_or_less_or_above_the_maximum_are_rejected(string hours)
    {
        decimal value = decimal.Parse(hours, CultureInfo.InvariantCulture);

        Result<WeeklyCapacity> result = WeeklyCapacity.Create(value, TestPolicy.Standard);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("ResourcePool.WeeklyCapacityOutOfRange");
        error.Target.ShouldBe("WeeklyCapacityHours");
        error.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void The_maximum_comes_from_the_policy_not_from_a_constant()
    {
        WeeklyCapacityPolicy strictPolicy = new(defaultHours: 20m, maximumHours: 30m);

        WeeklyCapacity.Create(30m, strictPolicy).IsSuccess.ShouldBeTrue();
        Result<WeeklyCapacity> tooMany = WeeklyCapacity.Create(31m, strictPolicy);

        tooMany.Errors.ShouldHaveSingleItem().Message
            .ShouldBe("Weekly capacity must be more than 0 and at most 30 hours.");
    }

    [Fact]
    public void The_message_names_the_maximum_without_trailing_zeros()
    {
        WeeklyCapacityPolicy policy = new(40.0m, 60.0m);

        Result<WeeklyCapacity> result = WeeklyCapacity.Create(61m, policy);

        result.Errors.ShouldHaveSingleItem().Message
            .ShouldBe("Weekly capacity must be more than 0 and at most 60 hours.");
    }
}
