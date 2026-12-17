using PlanForge.Agents.Abstractions.Allocation;
using PlanForge.Agents.Abstractions.Risk;
using PlanForge.Agents.Agents.GapRiskReviewer;
using PlanForge.Agents.Risk;
using static PlanForge.Agents.Tests.TestData.AllocationBuilder;
using static PlanForge.Agents.Tests.TestData.RiskBuilder;

namespace PlanForge.Agents.Tests.Risk;

public sealed class RiskReviewVerifierTests
{
    private const int MaxReferences = 2;

    private static readonly string _candidate = Id(3).Value.ToString("D");

    private static ProposedNarrative Narrative(string findingId, string text = "It puts delivery at risk.", string? recommendation = null, string? member = null) =>
        new(findingId, text, recommendation, member, []);

    private static IReadOnlyList<RiskNarrative> Verify(params ProposedNarrative[] proposed) => RiskReviewVerifier.Verify(proposed, DemoPlan.Request, MaxReferences);

    [Fact]
    public void A_hire_for_a_task_nobody_holds_is_kept()
    {
        RiskNarrative kept = Verify(Narrative("R1", recommendation: "Hire")).ShouldHaveSingleItem();

        kept.FindingId.ShouldBe("R1");
        kept.Text.ShouldBe("It puts delivery at risk.");
        kept.Recommendation.ShouldBe(RecommendationKind.Hire);
        kept.UpskillMemberId.ShouldBeNull();
        kept.ExternalReferences.ShouldBeEmpty();
    }

    [Fact]
    public void An_upskill_naming_a_candidate_is_kept_with_the_member()
    {
        RiskNarrative kept = Verify(Narrative("R1", recommendation: "Upskill", member: _candidate)).ShouldHaveSingleItem();

        kept.Recommendation.ShouldBe(RecommendationKind.Upskill);
        kept.UpskillMemberId.ShouldBe(Id(3));
    }

    [Fact]
    public void The_recommendation_word_is_read_without_regard_to_case()
    {
        Verify(Narrative("R1", recommendation: "hire")).Single().Recommendation.ShouldBe(RecommendationKind.Hire);
    }

    [Theory]
    [InlineData("Upskill", null)]
    [InlineData("Upskill", "not-a-guid")]
    [InlineData("Upskill", "00000001-0000-0000-0000-000000000000")]
    [InlineData("Hire", "00000003-0000-0000-0000-000000000000")]
    [InlineData("Promote", null)]
    [InlineData(null, null)]
    public void An_unassignable_item_with_a_recommendation_C_sharp_cannot_accept_is_dropped(string? recommendation, string? member)
    {
        Verify(Narrative("R1", recommendation: recommendation, member: member)).ShouldBeEmpty();
    }

    [Fact]
    public void An_upskill_is_dropped_when_the_candidate_list_is_empty()
    {
        AllocationRequest input = Request(Pool(Person(1, 40m, "Y")), Task("T1", "X", 10m));
        RiskReviewRequest request = ReviewRequest(input, Analyse(input));
        ProposedNarrative upskill = Narrative("R1", recommendation: "Upskill", member: _candidate);

        RiskReviewVerifier.Verify([upskill], request, MaxReferences).ShouldBeEmpty();
    }

    [Fact]
    public void A_pin_caused_task_keeps_its_text_but_never_a_recommendation()
    {
        Verify(Narrative("R2")).ShouldHaveSingleItem().Recommendation.ShouldBeNull();
        Verify(Narrative("R2", recommendation: "Hire")).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("R3")]
    [InlineData("R4")]
    [InlineData("R6")]
    public void A_finding_that_is_not_unassignable_takes_text_only(string findingId)
    {
        Verify(Narrative(findingId)).ShouldHaveSingleItem().Recommendation.ShouldBeNull();
        Verify(Narrative(findingId, recommendation: "Hire")).ShouldBeEmpty();
        Verify(Narrative(findingId, member: _candidate)).ShouldBeEmpty();
    }

    [Fact]
    public void An_unknown_finding_is_dropped()
    {
        Verify(Narrative("R99"), Narrative("T1"), Narrative("")).ShouldBeEmpty();
    }

    [Fact]
    public void Only_the_first_narrative_per_finding_is_kept()
    {
        IReadOnlyList<RiskNarrative> kept = Verify(Narrative("R3", "First."), Narrative("R3", "Second."));

        kept.ShouldHaveSingleItem().Text.ShouldBe("First.");
    }

    [Fact]
    public void A_dropped_first_narrative_does_not_block_a_valid_second_one()
    {
        IReadOnlyList<RiskNarrative> kept = Verify(Narrative("R3", "Costs 12 hours."), Narrative("R3", "Second."));

        kept.ShouldHaveSingleItem().Text.ShouldBe("Second.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("It is at 97 percent.")]
    public void Blank_or_numeric_text_is_dropped(string text)
    {
        Verify(Narrative("R3", text)).ShouldBeEmpty();
    }

    [Fact]
    public void Text_over_the_length_cap_is_dropped()
    {
        Verify(Narrative("R3", new string('a', 401))).ShouldBeEmpty();
    }

    [Fact]
    public void Text_may_mention_a_finding_task_or_candidate_id()
    {
        Verify(Narrative("R3", $"See R1 and T1, and consider {_candidate} for it.")).ShouldHaveSingleItem();
    }

    [Fact]
    public void Text_may_not_mention_the_id_of_a_member_who_is_no_candidate()
    {
        Verify(Narrative("R3", $"Ask {Id(2).Value:D}.")).ShouldBeEmpty();
    }
}
