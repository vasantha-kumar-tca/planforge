using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Infrastructure.Tests.TestData;

internal static class TestPolicy
{
    public static WeeklyCapacityPolicy Standard { get; } = new(40m, 60m);
}
