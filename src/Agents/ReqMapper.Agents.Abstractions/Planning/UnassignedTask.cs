namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>A task nobody could take.</summary>
/// <param name="TaskId">The task.</param>
/// <param name="Reason">Why it has no assignee.</param>
public sealed record UnassignedTask(string TaskId, UnassignedReason Reason);
