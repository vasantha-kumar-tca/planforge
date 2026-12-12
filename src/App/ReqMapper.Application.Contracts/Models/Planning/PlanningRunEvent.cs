using ReqMapper.Domain.Planning;

namespace ReqMapper.Application.Contracts.Models.Planning;

/// <summary>What a watcher of a planning run receives: a saved state of the run, a line of an agent's draft text, or an external tool call.</summary>
public abstract record PlanningRunEvent
{
    /// <summary>The run the event belongs to.</summary>
    public abstract PlanningRunId RunId { get; }
}
