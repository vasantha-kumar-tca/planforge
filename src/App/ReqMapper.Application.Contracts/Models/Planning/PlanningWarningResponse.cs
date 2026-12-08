namespace ReqMapper.Application.Contracts.Models.Planning;

/// <summary>A limitation of a finished step the user should know about. <paramref name="Code"/> is machine-readable, <paramref name="Message"/> is the sentence to show.</summary>
public sealed record PlanningWarningResponse(string Stage, string Code, string Message);
