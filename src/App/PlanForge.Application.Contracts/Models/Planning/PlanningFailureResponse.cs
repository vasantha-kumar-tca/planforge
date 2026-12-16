namespace PlanForge.Application.Contracts.Models.Planning;

/// <summary>Why a run failed: a stable code and a message a person can read.</summary>
public sealed record PlanningFailureResponse(string Code, string Message);
