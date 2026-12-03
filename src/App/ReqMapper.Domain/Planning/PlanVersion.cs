using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Projects;

namespace ReqMapper.Domain.Planning;

/// <summary>
/// One version of a project's plan: the tasks and their allocation as the planning run proposed them (version 1),
/// or as they became after the user changed one estimate. A version never changes once created; an edit makes the
/// next version. This entity is the identity and history of the version; the plan itself (tasks, assignments,
/// pool, policy) is stored beside it by the host, because it is the agents library's data.
/// </summary>
/// <remarks>Numbers count up per project without gaps: 1, 2, 3.</remarks>
public sealed class PlanVersion
{
    private PlanVersion(
        PlanVersionId id,
        UserId ownerId,
        ProjectId projectId,
        PlanningRunId runId,
        int number,
        DateTimeOffset createdAt,
        PlanVersionId? basedOnVersionId,
        EstimateChange? estimateChange,
        IReadOnlyList<PinChange>? pinChanges,
        string? appliedSuggestionId)
    {
        Id = id;
        OwnerId = ownerId;
        ProjectId = projectId;
        RunId = runId;
        Number = number;
        CreatedAt = createdAt;
        BasedOnVersionId = basedOnVersionId;
        EstimateChange = estimateChange;
        PinChanges = pinChanges;
        AppliedSuggestionId = appliedSuggestionId;
    }

    // EF Core cannot bind the constructor's value objects to columns, so it needs this constructor and then
    // fills every property. The values are never read before that.
    private PlanVersion()
    {
    }

    public PlanVersionId Id { get; }

    /// <summary>The owner. Set once at creation and never changed (ADR 0012).</summary>
    public UserId OwnerId { get; }

    public ProjectId ProjectId { get; }

    /// <summary>The planning run that proposed the first version this one descends from.</summary>
    public PlanningRunId RunId { get; }

    /// <summary>1 for the version the run proposed; one more for each edit.</summary>
    public int Number { get; }

    public DateTimeOffset CreatedAt { get; }

    /// <summary><see langword="null"/> for the first version.</summary>
    public PlanVersionId? BasedOnVersionId { get; }

    /// <summary>The edit that made this version; <see langword="null"/> for the first version.</summary>
    public EstimateChange? EstimateChange { get; }

    /// <summary>
    /// The pins this version changed, when a pin or an applied suggestion made it; never empty. A version has an
    /// estimate change or pin changes, never both.
    /// </summary>
    public IReadOnlyList<PinChange>? PinChanges { get; }

    /// <summary>The ID of the matcher suggestion (<c>SG1</c>) whose pins made this version, if one did.</summary>
    public string? AppliedSuggestionId { get; }

    /// <summary>The version the run proposed. <paramref name="number"/> is the project's next free number.</summary>
    public static PlanVersion CreateFirst(
        UserId ownerId, ProjectId projectId, PlanningRunId runId, int number, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        if (ownerId == default)
        {
            throw new ArgumentException("A plan version needs an owner.", nameof(ownerId));
        }

        return new PlanVersion(PlanVersionId.New(), ownerId, projectId, runId, number, now, null, null, null, null);
    }

    /// <summary>The version that follows this one after the user's edit. This version is not changed.</summary>
    public PlanVersion CreateNext(EstimateChange change, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(change);

        return new PlanVersion(PlanVersionId.New(), OwnerId, ProjectId, RunId, Number + 1, now, Id, change, null, null);
    }

    /// <summary>
    /// The version that follows this one after pins changed, by the user or by applying a suggestion
    /// (<paramref name="suggestionId"/>). This version is not changed.
    /// </summary>
    public PlanVersion CreateNextWithPins(IReadOnlyList<PinChange> changes, string? suggestionId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(changes);
        if (changes.Count == 0)
        {
            throw new ArgumentException("A version made by pins needs at least one pin change.", nameof(changes));
        }

        return new PlanVersion(PlanVersionId.New(), OwnerId, ProjectId, RunId, Number + 1, now, Id, null, [.. changes], suggestionId);
    }
}
