namespace ReqMapper.Application.Models.Planning;

/// <summary>The scope a planning run is started with. No request at all means the entire pool.</summary>
/// <param name="Mode">One of the scope modes: EntirePool, Teams or BestTechnology.</param>
/// <param name="TeamIds">The picked teams; required for Teams and not allowed in the other modes.</param>
public sealed record StartPlanningRunRequest(string Mode, IReadOnlyList<Guid>? TeamIds);
