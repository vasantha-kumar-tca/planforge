namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>
/// The documents cannot be planned as they are (see <see cref="Reason"/>), so the run stops before analysis. It is the
/// last update of the stream: there is no blueprint, no task and no assignment.
/// </summary>
/// <param name="Summary">What is wrong with the documents, at most 400 characters. Contains untrusted text (file names, model fragments); show it as plain text.</param>
/// <param name="Questions">Two to five questions for the user. May contain untrusted text; show them as plain text.</param>
public sealed record ClarificationRequested(string Summary, IReadOnlyList<string> Questions) : PlanningUpdate
{
    /// <summary>Why the run stopped. Defaults to <see cref="ClarificationReason.NotBuildable"/>.</summary>
    public ClarificationReason Reason { get; init; } = ClarificationReason.NotBuildable;
}
