namespace PlanForge.Application.Contracts.Models.Planning;

/// <summary>What a run asks the user when the documents do not describe something to build: what they seem to ask for, and the questions to answer.</summary>
public sealed record PlanningClarificationResponse(string Summary, IReadOnlyList<string> Questions);
