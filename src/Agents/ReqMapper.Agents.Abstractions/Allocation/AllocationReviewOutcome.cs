namespace ReqMapper.Agents.Abstractions.Allocation;

/// <summary>How a review ended.</summary>
public enum AllocationReviewOutcome
{
    /// <summary>The model answered and the answer was verified.</summary>
    Completed,

    /// <summary>The host has configured no model for this agent and no default model.</summary>
    LlmNotConfigured,

    /// <summary>The model could not be reached or failed.</summary>
    LlmUnavailable,

    /// <summary>The model answered, but nothing usable survived, even after a repair attempt.</summary>
    InvalidModelResponse,
}
