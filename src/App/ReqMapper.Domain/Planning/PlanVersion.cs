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
        EstimateChange? estimateChange)
    {
        Id = id;
        OwnerId = ownerId;
        ProjectId = projectId;
        RunId = runId;
        Number = number;
        CreatedAt = createdAt;
        BasedOnVersionId = basedOnVersionId;
        EstimateChange = estimateChange;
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

    /// <summary>The version the run proposed. <paramref name="number"/> is the project's next free number.</summary>
    public static PlanVersion CreateFirst(
        UserId ownerId, ProjectId projectId, PlanningRunId runId, int number, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        if (ownerId == default)
        {
            throw new ArgumentException("A plan version needs an owner.", nameof(ownerId));
        }

        return new PlanVersion(PlanVersionId.New(), ownerId, projectId, runId, number, now, null, null);
    }

    /// <summary>The version that follows this one after the user's edit. This version is not changed.</summary>
    public PlanVersion CreateNext(EstimateChange change, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(change);

        return new PlanVersion(PlanVersionId.New(), OwnerId, ProjectId, RunId, Number + 1, now, Id, change);
    }
}
