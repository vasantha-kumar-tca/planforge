namespace ReqMapper.Application.Planning;

/// <summary>How a planning job begins.</summary>
public enum PlanningJobKind
{
    /// <summary>A new run, or one that was interrupted before its first checkpoint.</summary>
    Start,

    /// <summary>A run that was interrupted and has a checkpoint to continue from.</summary>
    Resume,
}
