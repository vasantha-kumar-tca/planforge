namespace ReqMapper.Application.Models.Planning;

public sealed record StartPlanningRunCommand(Guid ProjectId, StartPlanningRunRequest? Request = null);
