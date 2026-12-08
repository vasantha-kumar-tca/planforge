using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Application.Tests.Helpers.Plans;

public sealed class PlanMemberNameBuilderTests
{
    [Fact]
    public void Team_members_are_named_and_a_placeholder_is_named_by_its_label()
    {
        TeamMember rahul = MemberBuilder.Valid("Rahul Mehta");
        var placeholderId = new ReqMapper.Agents.Abstractions.Matching.MemberId(MemberId.New().Value);
        PlanContent content = PlanVersionBuilder.First().Content with { Placeholders = [new PlanPlaceholder(placeholderId, "Senior Angular dev")] };

        Dictionary<Guid, string> names = PlanMemberNameBuilder.Build([rahul], content);

        PlanMemberNames.Of(rahul.Id.Value, names).ShouldBe("Rahul Mehta");
        PlanMemberNames.Of(placeholderId.Value, names).ShouldBe("Senior Angular dev");
    }

    [Fact]
    public void A_deleted_team_member_who_is_not_a_placeholder_has_no_name()
    {
        PlanContent content = PlanVersionBuilder.First().Content;

        Dictionary<Guid, string> names = PlanMemberNameBuilder.Build(new List<TeamMember>(), content);

        PlanMemberNames.Of(PlanVersionBuilder.MemberId, names).ShouldBeNull();
    }
}
