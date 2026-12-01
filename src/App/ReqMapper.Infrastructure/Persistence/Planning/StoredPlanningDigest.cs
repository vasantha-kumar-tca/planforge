using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Planning;

namespace ReqMapper.Infrastructure.Persistence.Planning;

/// <summary>
/// The result of a completed run as stored: the agents library's digest as JSON. It is a storage
/// detail of <see cref="Repositories.PlanningRunRepository"/>, so it is not a domain type; the
/// digest's shape belongs to the library and changes with it, not with a migration.
/// </summary>
internal sealed class StoredPlanningDigest
{
    public StoredPlanningDigest(PlanningRunId runId, UserId ownerId, string json, DateTimeOffset createdAt)
    {
        RunId = runId;
        OwnerId = ownerId;
        Json = json;
        CreatedAt = createdAt;
    }

    public PlanningRunId RunId { get; }

    public UserId OwnerId { get; }

    public string Json { get; }

    public DateTimeOffset CreatedAt { get; }
}
