using PlanForge.Domain.Planning;
using PlanForge.Domain.Results;

namespace PlanForge.Domain.Tests.Planning;

public sealed class PlanningClarificationTests
{
    private static string[] Questions(int count) => [.. Enumerable.Range(1, count).Select(number => $"Question {number}?")];

    [Fact]
    public void A_summary_and_questions_within_the_limits_are_kept()
    {
        Result<PlanningClarification> result = PlanningClarification.Create(ClarificationReason.NotBuildable, "A novel.", Questions(2));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Summary.ShouldBe("A novel.");
        result.Value.Questions.ShouldBe(Questions(2));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void The_question_count_boundaries_are_accepted(int count)
    {
        PlanningClarification.Create(ClarificationReason.NotBuildable, "Summary", Questions(count)).IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(6)]
    public void Too_few_or_too_many_questions_are_rejected(int count)
    {
        Result<PlanningClarification> result = PlanningClarification.Create(ClarificationReason.NotBuildable, "Summary", Questions(count));

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.ClarificationInvalid);
    }

    [Fact]
    public void The_summary_length_boundary_is_accepted_and_one_more_is_rejected()
    {
        PlanningClarification.Create(ClarificationReason.NotBuildable, new string('s', PlanningRunLimits.MaxClarificationSummaryLength), Questions(2)).IsSuccess.ShouldBeTrue();
        PlanningClarification.Create(ClarificationReason.NotBuildable, new string('s', PlanningRunLimits.MaxClarificationSummaryLength + 1), Questions(2)).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void The_question_length_boundary_is_accepted_and_one_more_is_rejected()
    {
        PlanningClarification.Create(ClarificationReason.NotBuildable, "Summary", ["Fine?", new string('q', PlanningRunLimits.MaxClarificationQuestionLength)]).IsSuccess.ShouldBeTrue();
        PlanningClarification.Create(ClarificationReason.NotBuildable, "Summary", ["Fine?", new string('q', PlanningRunLimits.MaxClarificationQuestionLength + 1)]).IsFailure.ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_summary_is_rejected(string summary)
    {
        PlanningClarification.Create(ClarificationReason.NotBuildable, summary, Questions(2)).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void A_blank_question_is_rejected()
    {
        PlanningClarification.Create(ClarificationReason.NotBuildable, "Summary", ["Fine?", "  "]).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Missing_arguments_are_programmer_errors()
    {
        Should.Throw<ArgumentNullException>(() => PlanningClarification.Create(ClarificationReason.NotBuildable, null!, Questions(1)));
        Should.Throw<ArgumentNullException>(() => PlanningClarification.Create(ClarificationReason.NotBuildable, "Summary", null!));
    }

    [Fact]
    public void The_questions_are_a_copy_that_later_changes_to_the_input_do_not_affect()
    {
        List<string> input = [.. Questions(2)];

        PlanningClarification clarification = PlanningClarification.Create(ClarificationReason.NotBuildable, "Summary", input).Value;
        input.Add("Another?");

        clarification.Questions.Count.ShouldBe(2);
    }

    [Theory]
    [InlineData(ClarificationReason.NotBuildable)]
    [InlineData(ClarificationReason.DifferentProducts)]
    [InlineData(ClarificationReason.ConflictingDocuments)]
    public void Every_reason_is_valid_and_is_kept(ClarificationReason reason)
    {
        Result<PlanningClarification> result = PlanningClarification.Create(reason, "Summary", Questions(2));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Reason.ShouldBe(reason);
    }

    [Fact]
    public void A_reason_that_is_not_defined_is_rejected()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => PlanningClarification.Create((ClarificationReason)99, "Summary", Questions(2)));
    }

    [Fact]
    public void Not_buildable_is_the_default_so_rows_saved_before_reasons_read_as_it()
    {
        default(ClarificationReason).ShouldBe(ClarificationReason.NotBuildable);
    }
}
