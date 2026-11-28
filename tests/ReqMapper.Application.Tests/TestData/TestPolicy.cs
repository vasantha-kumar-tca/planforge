using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Application.Tests.TestData;

internal static class TestPolicy
{
    public const decimal DefaultHours = 40m;
    public const decimal MaximumHours = 60m;

    public static WeeklyCapacityPolicy Standard { get; } = new(DefaultHours, MaximumHours);
}
