namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>Asks the workflow to continue an interrupted run from its latest checkpoint.</summary>
/// <param name="RunId">The run's identifier.</param>
/// <param name="MapParallelism">The parallelism the run started with. The workflow's shape depends on it, so it must match.</param>
public sealed record ResumePlanning(PlanningRunId RunId, int MapParallelism);
