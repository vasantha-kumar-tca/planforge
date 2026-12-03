using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Agents.ResourceMatcher;
using ReqMapper.Agents.Allocation;
using static ReqMapper.Agents.Tests.TestData.AllocationBuilder;

namespace ReqMapper.Agents.Tests.Allocation;

public sealed class AllocationCommentaryVerifierTests
{
    private static string Member(int number) => Id(number).Value.ToString("D");

    /// <summary>T1 and T3 go to member 1, T2 to member 2, and T4 (skill Y, held by nobody) is unassigned.</summary>
    private static readonly AllocationReviewRequest _request = BuildRequest();

    private static AllocationReviewRequest BuildRequest()
    {
        AllocationRequest input = new(
            [Task("T1", "X", 30m), Task("T2", "X", 30m), Task("T3", "X", 10m), Task("T4", "Y", 5m)],
            Pool(Person(1, 40m, "X"), Person(2, 40m, "X")),
            Policy,
            Weeks,
            []);

        return new AllocationReviewRequest(
            [new PlanEpic("E1", "Epic", null)],
            [new PlanStory("S1.1", "E1", "Story", null)],
            input,
            new PlanAllocator().Allocate(input));
    }

    private static IReadOnlyList<AllocationExplanation> Verify(params ProposedExplanation[] proposed) =>
        AllocationCommentaryVerifier.Verify(proposed, _request);

    [Fact]
    public void An_explanation_of_a_real_assignment_is_kept()
    {
        Verify(new ProposedExplanation("T1", Member(1), "Holds the skill.")).ShouldHaveSingleItem().MemberId.ShouldBe(Id(1));
    }

    [Fact]
    public void An_explanation_of_an_unassigned_task_has_no_member_and_is_kept()
    {
        Verify(new ProposedExplanation("T4", null, "Nobody holds the skill.")).ShouldHaveSingleItem().MemberId.ShouldBeNull();
    }

    [Fact]
    public void An_unknown_task_is_dropped()
    {
        Verify(new ProposedExplanation("T9", Member(1), "Invented.")).ShouldBeEmpty();
    }

    [Fact]
    public void A_member_who_does_not_hold_the_task_is_dropped()
    {
        Verify(new ProposedExplanation("T1", Member(2), "Wrong person.")).ShouldBeEmpty();
    }

    [Fact]
    public void A_member_named_for_an_unassigned_task_is_dropped()
    {
        Verify(new ProposedExplanation("T4", Member(1), "Wrong.")).ShouldBeEmpty();
    }

    [Fact]
    public void No_member_for_an_assigned_task_is_dropped()
    {
        Verify(new ProposedExplanation("T1", null, "No owner.")).ShouldBeEmpty();
    }

    [Fact]
    public void A_member_id_that_is_not_a_guid_is_dropped()
    {
        Verify(new ProposedExplanation("T1", "Asha", "A name.")).ShouldBeEmpty();
    }

    [Fact]
    public void The_first_explanation_for_a_task_and_member_wins()
    {
        IReadOnlyList<AllocationExplanation> kept = Verify(
            new ProposedExplanation("T1", Member(1), "First."), new ProposedExplanation("T1", Member(1), "Second."));

        kept.ShouldHaveSingleItem().Text.ShouldBe("First.");
    }

    [Theory]
    [InlineData("Has 12 free hours.")]
    [InlineData("Works at 85% load.")]
    [InlineData("After T9 finishes.")]
    [InlineData("")]
    [InlineData("   ")]
    public void A_text_with_a_foreign_number_or_no_text_is_dropped(string text)
    {
        Verify(new ProposedExplanation("T1", Member(1), text)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("It follows T3 and belongs to S1.1.")]
    [InlineData("Part of E1, after T3.")]
    [InlineData("Done after S1.1.")]
    public void Known_task_story_and_epic_ids_may_appear_in_a_text(string text)
    {
        Verify(new ProposedExplanation("T1", Member(1), text)).ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("Needs ５０ hours.")]
    [InlineData("Needs ٥٠ hours.")]
    [InlineData("After T９ finishes.")]
    public void A_text_with_non_ascii_digits_is_dropped_like_one_with_ascii_digits(string text)
    {
        Verify(new ProposedExplanation("T1", Member(1), text)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("٥٠")]
    [InlineData("T９")]
    public void A_non_ascii_number_is_accepted_only_when_it_is_a_known_id(string knownId)
    {
        string text = $"Mentions {knownId} only.";

        AllocationCommentaryVerifier.IsAcceptableText(text, new HashSet<string> { knownId }).ShouldBeTrue();
        AllocationCommentaryVerifier.IsAcceptableText(text, new HashSet<string>()).ShouldBeFalse();
    }

    [Fact]
    public void A_text_over_the_length_cap_is_dropped()
    {
        string tooLong = new('a', AllocationReviewLimits.MaxTextCharacters + 1);

        Verify(new ProposedExplanation("T1", Member(1), tooLong)).ShouldBeEmpty();
    }
}
