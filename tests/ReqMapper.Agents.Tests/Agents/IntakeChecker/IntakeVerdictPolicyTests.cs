using ReqMapper.Agents.Agents.IntakeChecker;

namespace ReqMapper.Agents.Tests.Agents.IntakeChecker;

public sealed class IntakeVerdictPolicyTests
{
    private static IntakeDecision.Clarify Clarify(string summary, params string[] questions) =>
        IntakeVerdictPolicy.Decide(new IntakeVerdict(false, summary, questions)).ShouldBeOfType<IntakeDecision.Clarify>();

    [Fact]
    public void Something_to_build_proceeds_and_ignores_any_questions_and_summary()
    {
        IntakeDecision decision = IntakeVerdictPolicy.Decide(new IntakeVerdict(true, "Write a poem", ["Q1?", "Q2?"]));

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
        Should.Throw<ArgumentNullException>(() => IntakeVerdictPolicy.Decide(null!));
    }
}
