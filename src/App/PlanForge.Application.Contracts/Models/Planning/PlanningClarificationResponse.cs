namespace PlanForge.Application.Contracts.Models.Planning;

/// <summary>What a run asks the user when the documents cannot be planned as they are: what is wrong, and the questions to answer.</summary>
/// <param name="Summary">What is wrong with the documents. May contain file names; show it as plain text.</param>
/// <param name="Questions">The questions to answer.</param>
/// <param name="Reason">Why the run stopped: <c>NotBuildable</c>, <c>DifferentProducts</c> or <c>ConflictingDocuments</c>.</param>
public sealed record PlanningClarificationResponse(string Summary, IReadOnlyList<string> Questions, string Reason);
