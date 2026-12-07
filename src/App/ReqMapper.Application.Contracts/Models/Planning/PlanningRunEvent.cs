using ReqMapper.Domain.Planning;

namespace ReqMapper.Application.Contracts.Models.Planning;

/// <summary>What a watcher of a planning run receives: a saved state of the run, or a line of an agent's draft text.</summary>
public abstract record PlanningRunEvent
{
    /// <summary>The run the event belongs to.</summary>
    public abstract PlanningRunId RunId { get; }
}

/// <summary>A saved state of the run. Only snapshots can end a watcher's stream.</summary>
public sealed record PlanningRunSnapshot(PlanningRunResponse Run) : PlanningRunEvent
{
    public override PlanningRunId RunId => new(Run.RunId);
}

/// <summary>A line of draft text written while a stage works. It is never saved.</summary>
public sealed record PlanningAgentText(PlanningRunId Id, AgentTextResponse Text) : PlanningRunEvent
{
    public override PlanningRunId RunId => Id;
}
