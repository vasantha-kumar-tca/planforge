namespace ReqMapper.Application.Models.Planning;

/// <summary>The run that was started. The client follows it with the get-run route.</summary>
public sealed record StartPlanningRunResponse(Guid RunId);
