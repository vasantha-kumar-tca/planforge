namespace PlanForge.Domain.Planning;

/// <summary>Why a planning run ended with <see cref="PlanningRunStatus.NeedsClarification"/>. <see cref="NotBuildable"/> is the first value: rows saved before reasons existed read as it.</summary>
public enum ClarificationReason
{
    /// <summary>The documents describe nothing to build.</summary>
    NotBuildable,

    /// <summary>The documents describe two or more different products.</summary>
    DifferentProducts,

    /// <summary>Documents of one product contradict each other on budget, deadline, mandated technology or scope.</summary>
    ConflictingDocuments,
}
