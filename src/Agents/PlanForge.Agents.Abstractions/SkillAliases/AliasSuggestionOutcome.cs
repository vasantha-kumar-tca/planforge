namespace PlanForge.Agents.Abstractions.SkillAliases;

/// <summary>How a suggestion run ended.</summary>
public enum AliasSuggestionOutcome
{
    /// <summary>The model answered and the answer was verified.</summary>
    Completed,

    /// <summary>The host has configured no model for this agent and no default model.</summary>
    LlmNotConfigured,

    /// <summary>The model could not be reached or failed.</summary>
    LlmUnavailable,

    /// <summary>The model answered, but not in a form that could be used, even after a repair attempt.</summary>
    InvalidModelResponse,
}
