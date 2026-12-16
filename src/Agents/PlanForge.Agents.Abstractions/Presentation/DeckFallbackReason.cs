namespace PlanForge.Agents.Abstractions.Presentation;

/// <summary>Why a deck used fixed wording instead of the agent's prose.</summary>
public enum DeckFallbackReason
{
    /// <summary>The agent's prose was used.</summary>
    None,

    /// <summary>The host has configured no model for this agent and no default model.</summary>
    LlmNotConfigured,

    /// <summary>The model could not be reached or failed.</summary>
    LlmUnavailable,

    /// <summary>The model answered, but not with the required structure, even after a repair attempt.</summary>
    InvalidModelResponse,

    /// <summary>The model's prose contained a number that is not in the request, or text that was too long.</summary>
    FiguresRejected,
}
