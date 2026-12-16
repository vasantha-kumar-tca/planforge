using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Agents.IntakeChecker;
using PlanForge.Agents.Tests.TestData;

namespace PlanForge.Agents.Tests.Agents.IntakeChecker;

public sealed class IntakeVerdictPolicyTests
{
    private static IntakeDecision.Clarify Clarify(string summary, params string[] questions) =>
        IntakeVerdictPolicy.Decide(IntakeBuilder.NotBuildable(summary, questions), IntakeBuilder.Sample("a.pdf")).ShouldBeOfType<IntakeDecision.Clarify>();

    [Fact]
    public void Something_to_build_proceeds_and_ignores_any_questions_and_summary()
    {
        IntakeDecision decision = IntakeVerdictPolicy.Decide(new IntakeVerdict(true, "Write a poem", ["Q1?", "Q2?"], [], []), IntakeBuilder.Sample("a.pdf"));

        decision.ShouldBeOfType<IntakeDecision.Proceed>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Fewer_questions_than_the_minimum_are_topped_up_from_fixed_questions(int given)
    {
        string[] own = [.. Enumerable.Range(1, given).Select(number => $"Question {number}?")];

        IntakeDecision.Clarify decision = Clarify("Summary", own);

        decision.Questions.Count.ShouldBe(IntakeLimits.MinQuestions);
        decision.Questions.Take(given).ShouldBe(own);
        decision.Questions.Skip(given).ShouldAllBe(question => IntakeFallbackQuestions.All.Contains(question));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void Questions_between_the_minimum_and_the_maximum_are_kept_as_they_are(int given)
    {
        string[] own = [.. Enumerable.Range(1, given).Select(number => $"Question {number}?")];

        Clarify("Summary", own).Questions.ShouldBe(own);
    }

    [Fact]
    public void More_than_five_questions_keep_the_first_five()
    {
        string[] own = [.. Enumerable.Range(1, 9).Select(number => $"Question {number}?")];

        Clarify("Summary", own).Questions.ShouldBe(own.Take(IntakeLimits.MaxQuestions));
    }

    [Fact]
    public void Blank_and_over_long_questions_are_dropped_and_the_rest_trimmed()
    {
        string tooLong = new('x', IntakeLimits.MaxQuestionCharacters + 1);
        string longest = new('y', IntakeLimits.MaxQuestionCharacters);

        IntakeDecision.Clarify decision = Clarify("Summary", "  ", "", tooLong, "  What is it?  ", longest);

        decision.Questions.ShouldBe(["What is it?", longest]);
    }

    [Fact]
    public void Duplicate_questions_are_removed_ignoring_case_and_padding()
    {
        IntakeDecision.Clarify decision = Clarify("Summary", "Who uses it?", " WHO USES IT? ", "What does it do?");

        decision.Questions.ShouldBe(["Who uses it?", "What does it do?"]);
    }

    [Fact]
    public void A_fixed_question_is_never_added_twice()
    {
        IntakeDecision.Clarify decision = Clarify("Summary", IntakeFallbackQuestions.All[0].ToUpperInvariant());

        decision.Questions.Count.ShouldBe(IntakeLimits.MinQuestions);
        decision.Questions.Distinct(StringComparer.OrdinalIgnoreCase).Count().ShouldBe(decision.Questions.Count);
    }

    [Fact]
    public void A_summary_is_trimmed()
    {
        Clarify("  A novel on heartbreak.  ", "Q1?", "Q2?").Summary.ShouldBe("A novel on heartbreak.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_summary_becomes_the_fixed_text(string summary)
    {
        Clarify(summary, "Q1?", "Q2?").Summary.ShouldBe(IntakeFallbackQuestions.FallbackSummary);
    }

    [Fact]
    public void A_summary_longer_than_the_cap_is_cut_to_the_cap()
    {
        string summary = new('s', IntakeLimits.MaxSummaryCharacters + 50);

        Clarify(summary, "Q1?", "Q2?").Summary.Length.ShouldBe(IntakeLimits.MaxSummaryCharacters);
    }

    [Fact]
    public void A_summary_exactly_at_the_cap_is_kept()
    {
        string summary = new('s', IntakeLimits.MaxSummaryCharacters);

        Clarify(summary, "Q1?", "Q2?").Summary.ShouldBe(summary);
    }

    [Fact]
    public void A_null_verdict_is_rejected()
    {
        Should.Throw<ArgumentNullException>(() => IntakeVerdictPolicy.Decide(null!, IntakeBuilder.Sample("a.pdf")));
        Should.Throw<ArgumentNullException>(() => IntakeVerdictPolicy.Decide(IntakeBuilder.Buildable(), null!));
    }

    private static readonly IntakeSample _two = IntakeBuilder.Sample("TalentFlowAI.pdf", "Event Planning PRD.pdf");

    [Fact]
    public void Not_buildable_has_its_own_reason()
    {
        Clarify("Summary", "Q1?", "Q2?").Reason.ShouldBe(ClarificationReason.NotBuildable);
    }

    [Fact]
    public void Two_checked_products_stop_the_run_as_different_products()
    {
        IntakeVerdict verdict = IntakeBuilder.Buildable([IntakeBuilder.Product("hiring", 1), IntakeBuilder.Product("events", 2)]);

        IntakeDecision.Clarify decision = IntakeVerdictPolicy.Decide(verdict, _two).ShouldBeOfType<IntakeDecision.Clarify>();

        decision.Reason.ShouldBe(ClarificationReason.DifferentProducts);
        decision.Summary.ShouldContain("TalentFlowAI.pdf");
        decision.Summary.ShouldContain("Event Planning PRD.pdf");
    }

    [Fact]
    public void A_checked_conflict_stops_the_run_as_conflicting_documents()
    {
        IntakeVerdict verdict = IntakeBuilder.Buildable(
            [IntakeBuilder.Product("one", 1, 2)],
            [IntakeBuilder.Conflict(IntakeConflictTopic.MandatedTechnology, "React against Angular.", 1, 2)]);

        IntakeVerdictPolicy.Decide(verdict, _two).ShouldBeOfType<IntakeDecision.Clarify>().Reason.ShouldBe(ClarificationReason.ConflictingDocuments);
    }

    [Fact]
    public void One_product_and_no_conflict_proceeds()
    {
        IntakeVerdict verdict = IntakeBuilder.Buildable([IntakeBuilder.Product("one", 1, 2)]);

        IntakeVerdictPolicy.Decide(verdict, _two).ShouldBeOfType<IntakeDecision.Proceed>();
    }

    [Fact]
    public void Different_products_win_over_conflicts()
    {
        IntakeVerdict verdict = IntakeBuilder.Buildable(
            [IntakeBuilder.Product("hiring", 1), IntakeBuilder.Product("events", 2)],
            [IntakeBuilder.Conflict(IntakeConflictTopic.Budget, "Differs.", 1, 2)]);

        IntakeVerdictPolicy.Decide(verdict, _two).ShouldBeOfType<IntakeDecision.Clarify>().Reason.ShouldBe(ClarificationReason.DifferentProducts);
    }

    [Fact]
    public void Not_buildable_wins_over_products_and_conflicts()
    {
        IntakeVerdict verdict = new(
            false,
            "A poem.",
            [],
            [IntakeBuilder.Product("hiring", 1), IntakeBuilder.Product("events", 2)],
            [IntakeBuilder.Conflict(IntakeConflictTopic.Budget, "Differs.", 1, 2)]);

        IntakeVerdictPolicy.Decide(verdict, _two).ShouldBeOfType<IntakeDecision.Clarify>().Reason.ShouldBe(ClarificationReason.NotBuildable);
    }

    [Fact]
    public void A_single_document_proceeds_whatever_the_model_claims()
    {
        IntakeVerdict verdict = IntakeBuilder.Buildable(
            [IntakeBuilder.Product("first", 1), IntakeBuilder.Product("second", 1)],
            [IntakeBuilder.Conflict(IntakeConflictTopic.Budget, "Against itself.", 1, 1)]);

        IntakeVerdictPolicy.Decide(verdict, IntakeBuilder.Sample("a.pdf")).ShouldBeOfType<IntakeDecision.Proceed>();
    }

    [Fact]
    public void Two_products_stop_the_run_even_when_a_third_document_is_unassigned()
    {
        IntakeVerdict verdict = IntakeBuilder.Buildable([IntakeBuilder.Product("hiring", 1), IntakeBuilder.Product("events", 2)]);

        IntakeDecision.Clarify decision = IntakeVerdictPolicy.Decide(verdict, IntakeBuilder.Sample("a.pdf", "b.pdf", "unassigned.pdf")).ShouldBeOfType<IntakeDecision.Clarify>();

        decision.Summary.ShouldNotContain("unassigned.pdf");
    }
}
