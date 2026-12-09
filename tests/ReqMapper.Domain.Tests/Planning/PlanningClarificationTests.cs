using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.Tests.Planning;

public sealed class PlanningClarificationTests
{
    private static string[] Questions(int count) => [.. Enumerable.Range(1, count).Select(number => $"Question {number}?")];

    [Fact]
    public void A_summary_and_questions_within_the_limits_are_kept()
    {
        Result<PlanningClarification> result = PlanningClarification.Create("A novel.", Questions(2));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Summary.ShouldBe("A novel.");
        result.Value.Questions.ShouldBe(Questions(2));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void The_question_count_boundaries_are_accepted(int count)
    {
        PlanningClarification.Create("Summary", Questions(count)).IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(6)]
    public void Too_few_or_too_many_questions_are_rejected(int count)
    {
        Result<PlanningClarification> result = PlanningClarification.Create("Summary", Questions(count));

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.ClarificationInvalid);
    }

    [Fact]
    public void The_summary_length_boundary_is_accepted_and_one_more_is_rejected()
    {
        PlanningClarification.Create(new string('s', PlanningRunLimits.MaxClarificationSummaryLength), Questions(2)).IsSuccess.ShouldBeTrue();
        PlanningClarification.Create(new string('s', PlanningRunLimits.MaxClarificationSummaryLength + 1), Questions(2)).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void The_question_length_boundary_is_accepted_and_one_more_is_rejected()
    {
        PlanningClarification.Create("Summary", ["Fine?", new string('q', PlanningRunLimits.MaxClarificationQuestionLength)]).IsSuccess.ShouldBeTrue();
        PlanningClarification.Create("Summary", ["Fine?", new string('q', PlanningRunLimits.MaxClarificationQuestionLength + 1)]).IsFailure.ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_summary_is_rejected(string summary)
    {
        PlanningClarification.Create(summary, Questions(2)).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void A_blank_question_is_rejected()
    {
        PlanningClarification.Create("Summary", ["Fine?", "  "]).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Missing_arguments_are_programmer_errors()
    {
        Should.Throw<ArgumentNullException>(() => PlanningClarification.Create(null!, Questions(1)));
        Should.Throw<ArgumentNullException>(() => PlanningClarification.Create("Summary", null!));
    }

    [Fact]
    public void The_questions_are_a_copy_that_later_changes_to_the_input_do_not_affect()
    {
        List<string> input = [.. Questions(2)];

        PlanningClarification clarification = PlanningClarification.Create("Summary", input).Value;
        input.Add("Another?");

        clarification.Questions.Count.ShouldBe(2);
    }
}
