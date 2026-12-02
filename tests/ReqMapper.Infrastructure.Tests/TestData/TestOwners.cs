using ReqMapper.Application.Contracts.Services.Ownership;
using ReqMapper.Domain.Ownership;

namespace ReqMapper.Infrastructure.Tests.TestData;

/// <summary>Two fixed owners, so tests can show that one owner cannot see the other's data.</summary>
internal static class TestOwners
{
    public static UserId Alice { get; } = new(new Guid("a11ce000-0000-4000-8000-000000000001"));

    public static UserId Bob { get; } = new(new Guid("b0b00000-0000-4000-8000-000000000002"));

    /// <summary>A new owner. Tests that share a database use one each, so they never see each other's rows.</summary>
    public static UserId Fresh() => new(Guid.NewGuid());

    public static ICurrentUser CurrentUser(UserId id)
    {
        ICurrentUser currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(id);
        return currentUser;
    }
}
