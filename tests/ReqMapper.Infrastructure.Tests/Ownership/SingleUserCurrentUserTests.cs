using Microsoft.Extensions.Options;
using ReqMapper.Domain.Ownership;
using ReqMapper.Infrastructure.Ownership;

namespace ReqMapper.Infrastructure.Tests.Ownership;

public sealed class SingleUserCurrentUserTests
{
    [Fact]
    public void The_current_user_is_the_built_in_user_from_configuration()
    {
        var builtIn = new Guid("8b0f8f5e-2c4a-4f53-9d3e-6a1d2b7c9e01");
        var currentUser = new SingleUserCurrentUser(Options.Create(new OwnershipOptions { BuiltInUserId = builtIn }));

        currentUser.Id.ShouldBe(new UserId(builtIn));
    }

    [Fact]
    public void An_empty_built_in_user_id_is_rejected_by_the_options_validator()
    {
        var validator = new OwnershipOptionsValidator();

        ValidateOptionsResult result = validator.Validate(name: null, new OwnershipOptions { BuiltInUserId = Guid.Empty });

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("Ownership:BuiltInUserId");
    }

    [Fact]
    public void A_non_empty_built_in_user_id_is_accepted_by_the_options_validator()
    {
        var validator = new OwnershipOptionsValidator();

        ValidateOptionsResult result = validator.Validate(name: null, new OwnershipOptions { BuiltInUserId = Guid.NewGuid() });

        result.Succeeded.ShouldBeTrue();
    }
}
