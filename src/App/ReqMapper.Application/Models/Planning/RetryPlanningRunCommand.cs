namespace ReqMapper.Application.Models.Planning;

public sealed record RetryPlanningRunCommand(Guid ProjectId, Guid RunId);
