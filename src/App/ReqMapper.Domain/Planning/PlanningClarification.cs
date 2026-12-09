using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.Planning;

/// <summary>
/// What the user is asked when the documents do not describe something to build: a short summary of what they
/// ask for, and a few questions. The agents library promises these limits; the domain checks them again, because
/// it owns its invariants.
/// </summary>
public sealed record PlanningClarification
{
    private PlanningClarification(string summary, IReadOnlyList<string> questions)
    {
        Summary = summary;
        Questions = questions;
    }

    // EF Core fills the properties after creating the object.
    private PlanningClarification()
    {
        Summary = string.Empty;
        Questions = [];
    }

    public string Summary { get; private init; }

    public IReadOnlyList<string> Questions { get; private init; }

    /// <summary>Fails when the summary is blank or too long, or there are too few or too many questions, or a question is blank or too long.</summary>
    public static Result<PlanningClarification> Create(string summary, IReadOnlyList<string> questions)
    {
        ArgumentNullException.ThrowIfNull(summary);
        ArgumentNullException.ThrowIfNull(questions);

        bool valid = !string.IsNullOrWhiteSpace(summary)
            && summary.Length <= PlanningRunLimits.MaxClarificationSummaryLength
            && questions.Count is >= PlanningRunLimits.MinClarificationQuestions and <= PlanningRunLimits.MaxClarificationQuestions
            && questions.All(question => !string.IsNullOrWhiteSpace(question) && question.Length <= PlanningRunLimits.MaxClarificationQuestionLength);

        return valid
            ? Result.Success(new PlanningClarification(summary, [.. questions]))
            : Result.Failure<PlanningClarification>(PlanningRunErrors.ClarificationInvalid);
    }
}
