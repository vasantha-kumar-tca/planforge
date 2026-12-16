using PlanForge.Domain.Results;

namespace PlanForge.Domain.Planning;

/// <summary>
/// What the user is asked when the documents cannot be planned as they are (see <see cref="Reason"/>): a short
/// summary of what is wrong, and a few questions. The agents library promises these limits; the domain checks them again, because
/// it owns its invariants.
/// </summary>
public sealed record PlanningClarification
{
    private PlanningClarification(ClarificationReason reason, string summary, IReadOnlyList<string> questions)
    {
        Reason = reason;
        Summary = summary;
        Questions = questions;
    }

    // EF Core fills the properties after creating the object.
    private PlanningClarification()
    {
        Reason = ClarificationReason.NotBuildable;
        Summary = string.Empty;
        Questions = [];
    }

    public ClarificationReason Reason { get; private init; }

    public string Summary { get; private init; }

    public IReadOnlyList<string> Questions { get; private init; }

    /// <summary>Fails when the summary is blank or too long, or there are too few or too many questions, or a question is blank or too long.</summary>
    public static Result<PlanningClarification> Create(ClarificationReason reason, string summary, IReadOnlyList<string> questions)
    {
        if (!Enum.IsDefined(reason))
        {
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unknown clarification reason.");
        }

        ArgumentNullException.ThrowIfNull(summary);
        ArgumentNullException.ThrowIfNull(questions);

        bool valid = !string.IsNullOrWhiteSpace(summary)
            && summary.Length <= PlanningRunLimits.MaxClarificationSummaryLength
            && questions.Count is >= PlanningRunLimits.MinClarificationQuestions and <= PlanningRunLimits.MaxClarificationQuestions
            && questions.All(question => !string.IsNullOrWhiteSpace(question) && question.Length <= PlanningRunLimits.MaxClarificationQuestionLength);

        return valid
            ? Result.Success(new PlanningClarification(reason, summary, [.. questions]))
            : Result.Failure<PlanningClarification>(PlanningRunErrors.ClarificationInvalid);
    }
}
