namespace ReqMapper.Application.Models.Plans;

/// <summary>Asks for every version of a project's plan.</summary>
public sealed record ListPlanVersionsQuery(Guid ProjectId);
