namespace ReqMapper.Application.Models.WhatIf;

/// <summary>Why a What-If change cannot be applied. The name is sent to the client as text.</summary>
public enum WhatIfRejectionReason
{
    UnknownPerson,
    UnknownTask,
    NotOnPlan,
    AlreadyOnPlan,
    MemberNotQualified,
    ExceedsAvailableHours,
    LeaveLongerThanProject,
    CapacityOutOfRange,
    TaskNotPinned,
    PinUnchanged,
    ConflictingChanges,
    MissingDetail,
}
