using PlanForge.Domain.ResourcePool;

namespace PlanForge.Domain.Tests.ResourcePool;

public sealed class ExperiencePolicyTests
{
    [Fact]
    public void A_maximum_of_one_is_accepted()
    {
        new ExperiencePolicy(1).MaximumYears.ShouldBe(1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_maximum_below_one_throws(int maximumYears)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new ExperiencePolicy(maximumYears));
    }
}
