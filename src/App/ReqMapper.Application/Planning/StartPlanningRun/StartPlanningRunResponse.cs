namespace ReqMapper.Application.Planning.StartPlanningRun;

/// <summary>The run that was started. The client follows it with the get-run route.</summary>
public sealed record StartPlanningRunResponse(Guid RunId);
