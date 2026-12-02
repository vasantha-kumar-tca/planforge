namespace ReqMapper.Application.Models.Plans;

/// <summary>Hour sums over the whole plan, so the page does not add them up.</summary>
public sealed record PlanTotalsResponse(decimal EstimatedHours, decimal AssignedHours, decimal UnassignedHours, int UnassignedTaskCount);
