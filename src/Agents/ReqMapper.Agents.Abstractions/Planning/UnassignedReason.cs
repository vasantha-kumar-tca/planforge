namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>Why a task has no assignee.</summary>
public enum UnassignedReason
{
    /// <summary>No member holds the skill at the needed proficiency.</summary>
    NoQualifiedMember,

    /// <summary>Qualified members exist, but none has enough capacity left.</summary>
    InsufficientCapacity,

    /// <summary>The task is pinned to a member who does not hold the skill at the needed proficiency.</summary>
    PinnedMemberNotQualified,

    /// <summary>The task is pinned to a qualified member who does not have enough hours left for all of it.</summary>
    PinnedMemberOverCapacity,
}
