namespace ReqMapper.Domain.Planning;

/// <summary>
/// Where a planning run is. <see cref="Running"/> is the only state in which the workflow works.
/// A run pauses at <see cref="AwaitingBlueprintReview"/> until the user decides, then ends as
/// <see cref="BlueprintApproved"/>; or it stops as <see cref="Failed"/> and can be retried.
/// </summary>
public enum PlanningRunStatus
{
    Running,

    /// <summary>The blueprint is proposed and waits for the user's decision (checkpoint 1).</summary>
    AwaitingBlueprintReview,

    /// <summary>The user approved the blueprint. The last state of this version of the workflow.</summary>
    BlueprintApproved,

    /// <summary>Kept for runs of the first workflow version, which ended after the analysis. No run moves here any more.</summary>
    Completed,

    Failed,
}
