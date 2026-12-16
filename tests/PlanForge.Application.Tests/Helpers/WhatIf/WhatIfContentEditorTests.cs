using PlanForge.Agents.Abstractions.Allocation;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Helpers.WhatIf;
using PlanForge.Application.Models.WhatIf;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Planning;
using PlanForge.Domain.ResourcePool;
using MemberId = PlanForge.Agents.Abstractions.Matching.MemberId;

namespace PlanForge.Application.Tests.Helpers.WhatIf;

public sealed class WhatIfContentEditorTests
{
    private readonly ISkillNameNormaliser _normaliser = Substitute.For<ISkillNameNormaliser>();
    private readonly TeamMember _rahul = MemberBuilder.Valid("Rahul Mehta");
    private readonly TeamMember _priya = MemberBuilder.Valid("Priya Nair");

    public WhatIfContentEditorTests() =>
        _normaliser.ToKey(Arg.Any<string>()).Returns(call => call.Arg<string>().Trim().ToUpperInvariant());

    [Fact]
    public void Changes_are_applied_in_a_fixed_order_whatever_order_they_arrive_in()
    {
        PlanContent content = PlanVersionBuilder.WithPins(PlanVersionBuilder.First(memberId: _rahul.Id.Value), ("T1", _rahul.Id.Value)).Content;
        WhatIfVerdict[] arrivedBackwards =
        [
            Ready(WhatIfChange.Pin("T2", _priya.Id.Value)),
            Ready(WhatIfChange.AddMember(_priya.Id.Value, 40m)),
            Ready(WhatIfChange.RemoveMember(_rahul.Id.Value)),
        ];

        PlanContent edited = Editor().Edit(content, arrivedBackwards, [_rahul, _priya]);

        edited.Pool.Members.Select(member => member.MemberId.Value).ShouldBe([_priya.Id.Value]);
        edited.Pins.ShouldHaveSingleItem().ShouldBe(new TaskPin("T2", new MemberId(_priya.Id.Value)));
    }

    [Fact]
    public void Adding_a_member_copies_the_total_years_and_the_years_per_skill()
    {
        TeamMember arjun = MemberBuilder.WithYears(10, new SkillEntry("C#", 5, 7), new SkillEntry("SQL", 3));
        PlanContent content = PlanVersionBuilder.First(memberId: _rahul.Id.Value).Content;

        PlanContent edited = Editor().Edit(content, [Ready(WhatIfChange.AddMember(arjun.Id.Value, 40m))], [_rahul, arjun]);

        MemberAvailability added = edited.Pool.Members.Single(member => member.MemberId.Value == arjun.Id.Value);
        added.YearsOfExperience.ShouldBe(10);
        added.Skills.Select(skill => skill.YearsOfExperience).ShouldBe([7, null]);
    }

    [Fact]
    public void Removing_a_placeholder_takes_it_out_of_the_pool_the_placeholder_list_and_the_pins()
    {
        Guid placeholderId = Guid.NewGuid();
        StoredPlanVersion stored = PlanVersionBuilder.WithPins(PlanVersionBuilder.First(memberId: _rahul.Id.Value), ("T2", placeholderId));
        PlanContent content = stored.Content with
        {
            Pool = stored.Content.Pool with
            {
                Members = [.. stored.Content.Pool.Members, new MemberAvailability(new MemberId(placeholderId), [new SkillLevel("ANGULAR", 4)], 40m, 0m)],
            },
            Placeholders = [new PlanPlaceholder(new MemberId(placeholderId), "Angular dev")],
        };

        PlanContent edited = Editor().Edit(content, [Ready(WhatIfChange.RemoveMember(placeholderId))], [_rahul]);

        edited.Pool.Members.ShouldNotContain(member => member.MemberId.Value == placeholderId);
        edited.Placeholders.ShouldBeEmpty();
        edited.Pins.ShouldBeEmpty();
    }

    [Fact]
    public void A_placeholder_that_names_a_skill_twice_keeps_the_higher_level()
    {
        Guid placeholderId = Guid.NewGuid();
        WhatIfChangeRequest request = new(
            WhatIfChangeKinds.AddPlaceholder, placeholderId, null, null, 40m, null, "Angular dev",
            [new WhatIfPlaceholderSkillRequest("Angular", 2), new WhatIfPlaceholderSkillRequest(" angular ", 4), new WhatIfPlaceholderSkillRequest("Angular", 3)]);
        WhatIfVerdict verdict = new(WhatIfProposedChange.Of(request), request, WhatIfChange.AddPlaceholder(placeholderId, "Angular dev", 40m), null);

        PlanContent edited = Editor().Edit(PlanVersionBuilder.First(memberId: _rahul.Id.Value).Content, [verdict], [_rahul]);

        MemberAvailability added = edited.Pool.Members.Single(member => member.MemberId.Value == placeholderId);
        added.Skills.ShouldHaveSingleItem().ShouldBe(new SkillLevel("ANGULAR", 4));
        edited.Placeholders.ShouldHaveSingleItem().Label.ShouldBe("Angular dev");
    }

    private WhatIfContentEditor Editor() => new(_normaliser);

    private static WhatIfVerdict Ready(WhatIfChange change)
    {
        WhatIfChangeRequest request = new(change.Kind.ToString(), change.MemberId, null, null, null, change.TaskId, null, null);
        return new WhatIfVerdict(WhatIfProposedChange.Of(request), request, change, null);
    }
}
