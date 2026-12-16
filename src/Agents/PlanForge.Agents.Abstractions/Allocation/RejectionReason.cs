namespace PlanForge.Agents.Abstractions.Allocation;

/// <summary>Why a suggestion was refused.</summary>
public enum RejectionReason
{
    /// <summary>A pin names a task that is not in the plan.</summary>
    UnknownTask,

    /// <summary>A pin names a member who is not in the pool.</summary>
    UnknownMember,

    /// <summary>A pinned member does not hold the skill the task needs at the needed proficiency.</summary>
    MemberNotQualified,

    /// <summary>A pinned task does not fit the available hours of its member.</summary>
    ExceedsAvailableHours,

    /// <summary>Applying the suggestion would leave a task unassigned that has an assignee now.</summary>
    WouldUnassignOtherTask,

    /// <summary>A pin would override a pin the user set.</summary>
    ConflictsWithUserPin,

    /// <summary>Applying the suggestion would change no assignment.</summary>
    NoChange,
}
