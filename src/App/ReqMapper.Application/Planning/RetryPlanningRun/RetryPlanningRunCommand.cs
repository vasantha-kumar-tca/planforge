namespace ReqMapper.Application.Planning.RetryPlanningRun;

public sealed record RetryPlanningRunCommand(Guid ProjectId, Guid RunId);
