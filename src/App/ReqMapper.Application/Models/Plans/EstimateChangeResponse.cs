namespace ReqMapper.Application.Models.Plans;

/// <summary>The one edit that produced a plan version: a task's hours, before and after.</summary>
public sealed record EstimateChangeResponse(string TaskId, decimal FromHours, decimal ToHours);
