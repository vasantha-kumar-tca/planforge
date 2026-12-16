namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>Why a run failed.</summary>
public enum FailureCode
{
    /// <summary>Some chunks could not be analysed, even after a second try.</summary>
    ChunksNotAnalysed,

    /// <summary>No model is configured for the agent the step needs.</summary>
    LlmNotConfigured,

    /// <summary>The saved checkpoint comes from another workflow shape, so the run cannot continue. Start a new run.</summary>
    CheckpointNotResumable,

    /// <summary>Something unexpected went wrong.</summary>
    Unexpected,

    /// <summary>The Solution Architect gave no usable blueprint, or the decision of the user does not fit it.</summary>
    BlueprintInvalid,

    /// <summary>Every model configured for the step failed to answer.</summary>
    ModelUnavailable,

    /// <summary>The Task Decomposer gave no usable task breakdown, even after a repair attempt.</summary>
    TasksInvalid,
}
