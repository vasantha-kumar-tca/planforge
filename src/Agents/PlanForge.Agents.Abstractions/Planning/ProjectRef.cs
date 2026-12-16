namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>A project and the documents a run reads: the run's snapshot, taken when it started.</summary>
/// <param name="ProjectId">The project's identifier.</param>
/// <param name="DocumentIds">The documents to read, in reading order.</param>
public sealed record ProjectRef(Guid ProjectId, IReadOnlyList<Guid> DocumentIds);
