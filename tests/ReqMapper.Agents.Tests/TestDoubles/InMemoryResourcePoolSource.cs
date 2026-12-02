using ReqMapper.Agents.Abstractions.Matching;

namespace ReqMapper.Agents.Tests.TestDoubles;

/// <summary>A host pool source for tests: always the same snapshot and availability (empty unless given), and a count of how often it was read.</summary>
internal sealed class InMemoryResourcePoolSource(PoolSkillSnapshot snapshot, PoolAvailability? availability = null) : IResourcePoolSource
{
    public int Reads { get; private set; }

    public ValueTask<PoolSkillSnapshot> GetSkillSnapshotAsync(CancellationToken cancellationToken)
    {
        Reads++;

        return ValueTask.FromResult(snapshot);
    }

    public ValueTask<PoolAvailability> GetAvailabilityAsync(CancellationToken cancellationToken) =>
        ValueTask.FromResult(availability ?? new PoolAvailability([], []));
}
