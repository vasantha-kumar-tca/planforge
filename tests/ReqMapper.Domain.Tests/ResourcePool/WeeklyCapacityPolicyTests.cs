using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Domain.Tests.ResourcePool;

public sealed class WeeklyCapacityPolicyTests
{
    [Fact]
    public void A_default_equal_to_the_maximum_is_accepted()
    {
        WeeklyCapacityPolicy policy = new(40m, 40m);

        policy.DefaultHours.ShouldBe(40m);
        policy.MaximumHours.ShouldBe(40m);
    }

    [Fact]
    public void A_default_above_the_maximum_throws()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new WeeklyCapacityPolicy(70m, 60m));
    }

    [Theory]
    [InlineData(0, 60)]
    [InlineData(-1, 60)]
    [InlineData(40, 0)]
    [InlineData(40, -1)]
    public void A_zero_or_negative_value_throws(int defaultHours, int maximumHours)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new WeeklyCapacityPolicy(defaultHours, maximumHours));
    }
}
