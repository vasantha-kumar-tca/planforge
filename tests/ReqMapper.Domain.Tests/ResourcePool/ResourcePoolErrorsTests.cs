using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.Tests.ResourcePool;

public sealed class ResourcePoolErrorsTests
{
    [Fact]
    public void Not_found_for_a_member_id_names_the_id()
    {
        var id = MemberId.New();

        ResultError error = ResourcePoolErrors.TeamMemberNotFound(id);

        error.Code.ShouldBe("ResourcePool.TeamMemberNotFound");
        error.Type.ShouldBe(ErrorType.NotFound);
        error.Message.ShouldContain(id.Value.ToString());
    }

    [Fact]
    public void Not_found_for_a_raw_guid_is_the_same_error_as_for_a_member_id()
    {
        var id = MemberId.New();

        ResourcePoolErrors.TeamMemberNotFound(id.Value).ShouldBe(ResourcePoolErrors.TeamMemberNotFound(id));
    }

    [Fact]
    public void Not_found_accepts_the_empty_guid_that_cannot_be_a_member_id()
    {
        ResultError error = ResourcePoolErrors.TeamMemberNotFound(Guid.Empty);

        error.Type.ShouldBe(ErrorType.NotFound);
        error.Message.ShouldContain(Guid.Empty.ToString());
    }
}
