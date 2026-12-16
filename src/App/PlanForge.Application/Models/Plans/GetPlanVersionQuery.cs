namespace PlanForge.Application.Models.Plans;

public sealed record GetPlanVersionQuery(Guid ProjectId, Guid VersionId, PlanFilterRequest Filter);
