namespace PlanForge.Application.Contracts.Models.Planning;

/// <summary>How a planning job begins.</summary>
public enum PlanningJobKind
{
    /// <summary>A new run, or one that was interrupted before its first checkpoint.</summary>
    Start,

    /// <summary>A run that was interrupted and has a checkpoint to continue from.</summary>
    Resume,

    /// <summary>A run whose blueprint the user approved: the decision is applied. The job carries the decision.</summary>
    BlueprintDecision,

    /// <summary>A failed run the user retries from its checkpoint.</summary>
    Retry,
}
