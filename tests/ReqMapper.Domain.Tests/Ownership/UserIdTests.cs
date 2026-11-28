using ReqMapper.Domain.Ownership;

namespace ReqMapper.Domain.Tests.Ownership;

public sealed class UserIdTests
{
    [Fact]
    public void An_empty_guid_is_rejected()
    {
        Should.Throw<ArgumentException>(() => new UserId(Guid.Empty));
    }

    [Fact]
    public void Two_ids_with_the_same_guid_are_equal()
    {
        Guid guid = Guid.NewGuid();

        new UserId(guid).ShouldBe(new UserId(guid));
    }
}
