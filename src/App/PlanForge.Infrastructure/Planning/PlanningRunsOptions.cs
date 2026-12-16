namespace PlanForge.Infrastructure.Planning;

/// <summary>
/// How the host runs planning jobs, from configuration. Bound from <c>PlanningRuns</c>. How many chunks
/// the Analyst reads at once is a library setting (<c>PlanForgeAgents:MapParallelism</c>), not this one.
/// </summary>
public sealed class PlanningRunsOptions
{
    public const string SectionName = "PlanningRuns";

    /// <summary>How often a run may be resumed after restarts before it fails.</summary>
    public int MaxResumeAttempts { get; init; }
}
