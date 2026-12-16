namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>Why a run stopped to ask for clarification.</summary>
public enum ClarificationReason
{
    /// <summary>The documents describe nothing to build.</summary>
    NotBuildable,

    /// <summary>The documents describe two or more different products.</summary>
    DifferentProducts,

    /// <summary>Documents of one product contradict each other on budget, deadline, mandated technology or scope.</summary>
    ConflictingDocuments,
}
