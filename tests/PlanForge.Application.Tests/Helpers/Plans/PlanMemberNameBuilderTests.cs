using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Helpers.Plans;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.ResourcePool;

namespace PlanForge.Application.Tests.Helpers.Plans;

public sealed class PlanMemberNameBuilderTests
{
    [Fact]
    public void Team_members_are_named_and_a_placeholder_is_named_by_its_label()
    {
        TeamMember rahul = MemberBuilder.Valid("Rahul Mehta");
        var placeholderId = new PlanForge.Agents.Abstractions.Matching.MemberId(MemberId.New().Value);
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
