namespace PlanForge.Application.Models.Planning;

/// <summary>The answer to a decision or a retry: the run keeps going in the background. The client follows it with the events route.</summary>
public sealed record PlanningRunAccepted(Guid RunId);
