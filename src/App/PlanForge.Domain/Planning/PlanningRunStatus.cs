namespace PlanForge.Domain.Planning;

/// <summary>
/// Where a planning run is. <see cref="Running"/> is the only state in which the workflow works.
/// A run pauses at <see cref="AwaitingBlueprintReview"/> until the user decides, then runs on to
/// <see cref="PlanReady"/>; or it ends as <see cref="NeedsClarification"/> before any analysis; or it stops as <see cref="Failed"/> and can be retried.
/// </summary>
public enum PlanningRunStatus
{
    Running,

    /// <summary>The blueprint is proposed and waits for the user's decision (checkpoint 1).</summary>
    AwaitingBlueprintReview,

    /// <summary>Kept for runs of the second workflow version, which ended when the user approved. No run moves here any more.</summary>
    BlueprintApproved,

    /// <summary>Kept for runs of the first workflow version, which ended after the analysis. No run moves here any more.</summary>
    Completed,

    Failed,

    /// <summary>The tasks are broken down and allocated, and plan version 1 is saved. The last state of a run.</summary>
    PlanReady,

    /// <summary>The documents do not describe something to build. The run ended with questions for the user. The last state of a run.</summary>
    NeedsClarification,
}
