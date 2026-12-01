namespace ReqMapper.Domain.Planning;

/// <summary>Where a planning run is: <see cref="Running"/> until it ends as <see cref="Completed"/> or <see cref="Failed"/>.</summary>
public enum PlanningRunStatus
{
    Running,
    Completed,
    Failed,
}
