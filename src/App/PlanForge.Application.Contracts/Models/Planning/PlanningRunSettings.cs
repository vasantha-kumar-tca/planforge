namespace PlanForge.Application.Contracts.Models.Planning;

/// <summary>
/// The planning values the use cases need, supplied by the infrastructure layer from configuration.
/// </summary>
/// <param name="MapParallelism">How many chunks the Requirements Analyst reads at the same time.</param>
/// <param name="MaxResumeAttempts">How often a run may be resumed after restarts before it fails.</param>
public sealed record PlanningRunSettings(int MapParallelism, int MaxResumeAttempts);
