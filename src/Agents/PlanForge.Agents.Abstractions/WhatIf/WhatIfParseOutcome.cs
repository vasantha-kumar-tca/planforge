namespace PlanForge.Agents.Abstractions.WhatIf;

/// <summary>How a What-If parse ended.</summary>
public enum WhatIfParseOutcome
{
    /// <summary>The model answered and the answer was verified. It may hold no changes.</summary>
    Completed,

    /// <summary>The host has configured no model for this agent and no default model.</summary>
    LlmNotConfigured,

    /// <summary>The model could not be reached or failed.</summary>
    LlmUnavailable,

    /// <summary>The model answered, but not in a form that could be used, even after a repair attempt, or the answer broke a rule.</summary>
    InvalidModelResponse,
}
