namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>Why a task has no assignee.</summary>
public enum UnassignedReason
{
    /// <summary>No member holds the skill at the needed proficiency.</summary>
    NoQualifiedMember,

    /// <summary>Qualified members exist, but none has enough capacity left.</summary>
    InsufficientCapacity,
}
