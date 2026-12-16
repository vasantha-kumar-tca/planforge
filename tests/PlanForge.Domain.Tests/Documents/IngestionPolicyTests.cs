using PlanForge.Domain.Documents;

namespace PlanForge.Domain.Tests.Documents;

public sealed class IngestionPolicyTests
{
    [Fact]
    public void A_policy_carries_its_limits()
    {
        var policy = new IngestionPolicy(104_857_600, 500, 3);

        policy.MaxFileBytes.ShouldBe(104_857_600);
        policy.MaxChunksPerDocument.ShouldBe(500);
        policy.MaxProcessingAttempts.ShouldBe(3);
    }

    [Fact]
    public void The_smallest_valid_limits_are_one()
    {
        var policy = new IngestionPolicy(1, 1, 1);

        policy.MaxFileBytes.ShouldBe(1);
    }

    [Theory]
    [InlineData(0, 500, 3)]
    [InlineData(-1, 500, 3)]
    [InlineData(1, 0, 3)]
    [InlineData(1, -1, 3)]
    [InlineData(1, 500, 0)]
    [InlineData(1, 500, -1)]
    public void A_limit_of_zero_or_less_is_a_programmer_error(long bytes, int chunks, int attempts)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new IngestionPolicy(bytes, chunks, attempts));
    }
}
