using PlanForge.Agents.Abstractions.WhatIf;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Helpers.WhatIf;
using PlanForge.Application.Models.WhatIf;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.ResourcePool;

namespace PlanForge.Application.Tests.Helpers.WhatIf;

public sealed class WhatIfParseMapperTests
{
    private readonly TeamMember _rahul = MemberBuilder.Valid("Rahul Mehta");
    private readonly TeamMember _priya = MemberBuilder.Valid("Priya Nair");

    [Fact]
    public void Adding_a_named_person_becomes_an_add_member_change_for_that_person()
    {
        (PlanContent content, WhatIfPeople people) = PlanWith(_rahul, _priya);

        WhatIfProposedChange change = WhatIfParseMapper.Map(Parsed("addPerson", "Priya"), people, content);

        change.Request.Kind.ShouldBe(WhatIfChangeKinds.AddMember);
        change.Request.MemberId.ShouldBe(_priya.Id.Value);
        change.Request.MentionedName.ShouldBe("Priya");
        change.Unresolved.ShouldBeNull();
    }

    [Fact]
    public void A_parser_kind_the_verifier_would_have_refused_is_an_unexpected_error()
    {
        (PlanContent content, WhatIfPeople people) = PlanWith(_rahul);

        Should.Throw<ArgumentOutOfRangeException>(() => WhatIfParseMapper.Map(Parsed("teleport", "Rahul"), people, content));
    }

    [Fact]
    public void A_request_sent_back_with_an_unknown_name_is_still_an_unknown_person()
    {
        (_, WhatIfPeople people) = PlanWith(_rahul);
        WhatIfChangeRequest request = new(WhatIfChangeKinds.Leave, null, 1m, null, null, null, null, null, "Sunita");

        WhatIfProposedChange change = WhatIfParseMapper.Restore(request, people);

        change.Unresolved.ShouldBe(WhatIfRejectionReason.UnknownPerson);
        change.MentionedName.ShouldBe("Sunita");
    }

    [Fact]
    public void A_request_sent_back_with_an_ID_is_not_resolved_again()
    {
        (_, WhatIfPeople people) = PlanWith(_rahul, _priya);
        WhatIfChangeRequest request = new(WhatIfChangeKinds.Leave, _rahul.Id.Value, 1m, null, null, null, null, null, "Priya");

        WhatIfProposedChange change = WhatIfParseMapper.Restore(request, people);

        change.Request.MemberId.ShouldBe(_rahul.Id.Value);
        change.Candidates.ShouldBeEmpty();
    }

    private (PlanContent Content, WhatIfPeople People) PlanWith(params TeamMember[] team)
    {
        PlanContent content = PlanVersionBuilder.First(memberId: _rahul.Id.Value).Content;
        return (content, WhatIfPeople.Build(content, team));
    }

    private static ParsedWhatIfChange Parsed(string kind, string person) => new(kind, person, null, null, null, null, null, null);
}
