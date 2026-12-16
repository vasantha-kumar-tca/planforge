using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Helpers.WhatIf;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.ResourcePool;

namespace PlanForge.Application.Tests.Helpers.WhatIf;

public sealed class WhatIfPersonResolverTests
{
    private readonly TeamMember _rahulMehta = MemberBuilder.Valid("Rahul Mehta");
    private readonly TeamMember _rahulShah = MemberBuilder.Valid("Rahul Shah");
    private readonly TeamMember _priya = MemberBuilder.Valid("Priya Nair");

    [Fact]
    public void A_full_name_finds_one_person_whatever_the_case()
    {
        WhatIfPeople people = PeopleOf(_rahulMehta, _rahulShah);

        IReadOnlyList<WhatIfPerson> found = WhatIfPersonResolver.Resolve("rahul SHAH", people);

        found.ShouldHaveSingleItem().Id.ShouldBe(_rahulShah.Id.Value);
    }

    [Fact]
    public void A_first_name_shared_by_two_people_gives_both()
    {
        IReadOnlyList<WhatIfPerson> found = WhatIfPersonResolver.Resolve("Rahul", PeopleOf(_rahulMehta, _rahulShah, _priya));

        found.Select(person => person.Id).ShouldBe([_rahulMehta.Id.Value, _rahulShah.Id.Value], ignoreOrder: true);
    }

    [Fact]
    public void A_name_nobody_has_gives_nobody()
    {
        WhatIfPersonResolver.Resolve("Sunita", PeopleOf(_rahulMehta, _priya)).ShouldBeEmpty();
    }

    [Fact]
    public void A_person_on_the_plan_wins_over_a_pool_person_with_the_same_first_name()
    {
        StoredPlanVersion stored = PlanVersionBuilder.First(memberId: _rahulMehta.Id.Value);
        WhatIfPeople people = WhatIfPeople.Build(stored.Content, [_rahulMehta, _rahulShah]);

        IReadOnlyList<WhatIfPerson> found = WhatIfPersonResolver.Resolve("Rahul", people);

        WhatIfPerson only = found.ShouldHaveSingleItem();
        only.Id.ShouldBe(_rahulMehta.Id.Value);
        only.OnPlan.ShouldBeTrue();
    }

    [Fact]
    public void A_pool_person_the_plan_does_not_use_can_still_be_named()
    {
        StoredPlanVersion stored = PlanVersionBuilder.First(memberId: _rahulMehta.Id.Value);
        WhatIfPeople people = WhatIfPeople.Build(stored.Content, [_rahulMehta, _priya]);

        WhatIfPerson found = WhatIfPersonResolver.Resolve("Priya", people).ShouldHaveSingleItem();

        found.OnPlan.ShouldBeFalse();
    }

    private static WhatIfPeople PeopleOf(params TeamMember[] team) =>
        WhatIfPeople.Build(PlanVersionBuilder.First(memberId: Guid.NewGuid()).Content, team);
}
