using Microsoft.Extensions.Options;
using PlanForge.Domain.Ownership;
using PlanForge.Infrastructure.Ownership;

namespace PlanForge.Infrastructure.Tests.Ownership;

public sealed class JobCurrentUserTests
{
    private static readonly Guid _builtIn = new("8b0f8f5e-2c4a-4f53-9d3e-6a1d2b7c9e01");

    [Fact]
    public void Without_an_assigned_owner_it_is_the_built_in_user()
    {
        JobCurrentUser user = Create();

        user.Id.ShouldBe(new UserId(_builtIn));
    }

    [Fact]
    public void An_assigned_owner_replaces_the_built_in_user()
    {
        JobCurrentUser user = Create();
        var owner = new UserId(Guid.NewGuid());

        user.Assign(owner);

        user.Id.ShouldBe(owner);
    }

    [Fact]
    public void The_owner_can_be_assigned_only_once()
    {
        JobCurrentUser user = Create();
        user.Assign(new UserId(Guid.NewGuid()));

        Should.Throw<InvalidOperationException>(() => user.Assign(new UserId(Guid.NewGuid())));
    }

    private static JobCurrentUser Create() =>
        new(new SingleUserCurrentUser(Options.Create(new OwnershipOptions { BuiltInUserId = _builtIn })));
}
