using PlanForge.Domain.ResourcePool;

namespace PlanForge.Application.Tests.TestData;

internal static class TestPolicy
{
    public const decimal DefaultHours = 40m;
    public const decimal MaximumHours = 60m;

    public const int MaximumYears = 50;

    public static WeeklyCapacityPolicy Standard { get; } = new(DefaultHours, MaximumHours);

    public static ExperiencePolicy Experience { get; } = new(MaximumYears);
}
