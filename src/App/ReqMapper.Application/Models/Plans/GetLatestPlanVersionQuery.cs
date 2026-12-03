namespace ReqMapper.Application.Models.Plans;

public sealed record GetLatestPlanVersionQuery(Guid ProjectId, PlanFilterRequest Filter);
