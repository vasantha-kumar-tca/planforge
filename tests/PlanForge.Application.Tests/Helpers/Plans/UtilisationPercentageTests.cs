using PlanForge.Application.Helpers.Plans;

namespace PlanForge.Application.Tests.Helpers.Plans;

public sealed class UtilisationPercentageTests
{
    [Theory]
    [InlineData(20, 256, 7.8)]
    [InlineData(0, 40, 0)]
    [InlineData(50, 40, 125)]
    public void It_is_assigned_over_available_to_one_decimal(double assigned, double available, double expected)
    {
        UtilisationPercentage.Of((decimal)assigned, (decimal)available).ShouldBe((decimal)expected);
    }

    [Fact]
    public void It_is_undefined_without_available_hours()
    {
        UtilisationPercentage.Of(5m, 0m).ShouldBeNull();
    }
}
