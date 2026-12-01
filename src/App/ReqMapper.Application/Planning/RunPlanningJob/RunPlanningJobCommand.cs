namespace ReqMapper.Application.Planning.RunPlanningJob;

public sealed record RunPlanningJobCommand(Guid RunId, PlanningJobKind Kind);
