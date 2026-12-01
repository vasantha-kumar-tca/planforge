using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Planning;

namespace ReqMapper.Infrastructure.Persistence.Planning;

/// <summary>
/// The blueprint of a run as stored: the agents library's blueprint as JSON, the one the architect proposed and,
/// after the user approved, the approved one. Like <see cref="StoredPlanningDigest"/> it is a storage detail
/// of <see cref="Repositories.PlanningRunRepository"/>, not a domain type.
/// </summary>
internal sealed class StoredPlanningBlueprint
{
    public StoredPlanningBlueprint(PlanningRunId runId, UserId ownerId, string proposedJson, DateTimeOffset createdAt)
    {
        RunId = runId;
        OwnerId = ownerId;
        ProposedJson = proposedJson;
        CreatedAt = createdAt;
    }

    public PlanningRunId RunId { get; }

    public UserId OwnerId { get; }

    public string ProposedJson { get; set; }

    /// <summary>Set when the user approved; <see langword="null"/> before.</summary>
    public string? ApprovedJson { get; set; }

    public DateTimeOffset? ApprovedAt { get; set; }

    public DateTimeOffset CreatedAt { get; }
}
