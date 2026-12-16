namespace PlanForge.Api.Endpoints.Plans;

/// <summary>
/// The body of an estimate change: the task and its new hours. A missing field is passed on as an empty task ID or
/// as 0 hours, which the use case rejects with its own error.
/// </summary>
internal sealed record EstimateChangeRequest(string? TaskId, decimal? EstimatedHours);
