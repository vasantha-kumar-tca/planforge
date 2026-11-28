using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Domain.Tests.ResourcePool;

public sealed class MemberIdTests
{
    [Fact]
    public void An_empty_guid_is_rejected()
    {
        Should.Throw<ArgumentException>(() => new MemberId(Guid.Empty));
    }

    [Fact]
    public void New_creates_a_non_empty_id_each_time()
    {
        MemberId first = MemberId.New();
        MemberId second = MemberId.New();

        first.Value.ShouldNotBe(Guid.Empty);
        first.ShouldNotBe(second);
    }
}
