using ReqMapper.Domain.Planning;

namespace ReqMapper.Application.Contracts.Models.Planning;

/// <summary>A saved state of the run. Only snapshots can end a watcher's stream.</summary>
public sealed record PlanningRunSnapshot(PlanningRunResponse Run) : PlanningRunEvent
{
    public override PlanningRunId RunId => new(Run.RunId);
}
