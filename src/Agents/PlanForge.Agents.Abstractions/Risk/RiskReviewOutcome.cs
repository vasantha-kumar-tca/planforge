namespace PlanForge.Agents.Abstractions.Risk;

/// <summary>How a risk review ended.</summary>
public enum RiskReviewOutcome
{
    /// <summary>The review is verified, or there was nothing to review.</summary>
    Completed,

    /// <summary>The host has configured no model for this agent and no default model.</summary>
    LlmNotConfigured,

    /// <summary>The model could not be reached or failed.</summary>
    LlmUnavailable,

    /// <summary>The model answered, but nothing usable survived, even after a repair attempt.</summary>
    InvalidModelResponse,
}
