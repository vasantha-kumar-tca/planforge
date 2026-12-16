namespace PlanForge.Agents.Abstractions.BlueprintDiscussion;

/// <summary>How a discussion turn ended.</summary>
public enum BlueprintAdviceOutcome
{
    /// <summary>The model answered and the answer was cleaned; the change list may be empty.</summary>
    Completed,

    /// <summary>The host has configured no model for this agent and no default model.</summary>
    LlmNotConfigured,

    /// <summary>The model could not be reached or failed.</summary>
    LlmUnavailable,

    /// <summary>The model answered, but not in a form that could be used, even after a repair attempt.</summary>
    InvalidModelResponse,
}
